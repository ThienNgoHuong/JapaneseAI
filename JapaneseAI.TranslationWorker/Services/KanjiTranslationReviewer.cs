
using System.Net.Http.Json;
using System.Text.Json;
using JapaneseAI.TranslationWorker.Models;

namespace JapaneseAI.TranslationWorker.Services;

public sealed class KanjiTranslationReviewer
{
    private readonly HttpClient _httpClient;
    private readonly string _apiKey;
    private readonly string _model;

    public KanjiTranslationReviewer(
        HttpClient httpClient,
        string apiKey,
        string model)
    {
        _httpClient = httpClient;
        _apiKey = apiKey;
        _model = model;
    }

    public async Task<KanjiReviewResult> ReviewAsync(
        int kanjiId,
        string kanji,
        string englishMeanings,
        List<string> vietnameseMeanings,
        CancellationToken cancellationToken = default)
    {
        var prompt = $$"""
            You are a Japanese-Vietnamese dictionary translation reviewer.

            Review the Vietnamese meanings of the following Japanese Kanji.

            Kanji: {{kanji}}
            English meanings: {{englishMeanings}}
            Vietnamese meanings: {{JsonSerializer.Serialize(vietnameseMeanings)}}

            
            Requirements:
            - Act as a strict Japanese-Vietnamese dictionary quality reviewer.
            - Verify semantic accuracy against the English meanings.
            - Consider the Japanese Kanji context.
            - Pay special attention to botanical names, animal names,
              historical terms, and specialized vocabulary.
            - Do not assume an unfamiliar Vietnamese term is correct.
            - Distinguish common Vietnamese dictionary terms from
              unusual or potentially fabricated expressions.
            - Do not approve a translation merely because it sounds plausible.
            - Do not reject valid synonyms merely because wording differs.
            - If you cannot confidently verify a specialized term,
              set IsApproved to false and explain the uncertainty.
            - If IsApproved is false, provide corrected Vietnamese meanings.
            - If IsApproved is true, SuggestedMeanings must be empty.
            - Explain the decision briefly in Vietnamese.
            - Return valid JSON only, without Markdown.
            

            
            JSON format:
            {
                "KanjiId": {{kanjiId}},
                "IsApproved": true,
                "Reason": "Brief explanation in Vietnamese",
                "SuggestedMeanings": []
            }
                        
            STRICT JSON OUTPUT REQUIREMENTS:
            - Return exactly one valid JSON object.
            - Do not include Markdown, code fences, or explanatory text outside the JSON.
            - All JSON strings must be properly escaped.
            - Do not use backslash characters in Reason or SuggestedMeanings.
            - Never produce invalid escape sequences such as \u or \i.
            - Write Japanese characters directly as Unicode characters.
            - Write Reason in natural Vietnamese, using a short and clear sentence.
            - Ensure the JSON is syntactically valid before returning it.
            
            """;


        var requestBody = new
        {
            contents = new[]
            {
                new
                {
                    parts = new[]
                    {
                        new { text = prompt }
                    }
                }
            },
            generationConfig = new
            {
                responseMimeType = "application/json",
                temperature = 0.1
            }
        };

        var url =
            $"https://generativelanguage.googleapis.com/v1beta/models/{_model}:generateContent";

        using var response = await GeminiRetryHelper.SendAsync(
            _httpClient,
            () =>
            {
                var request = new HttpRequestMessage(HttpMethod.Post, url);
                request.Headers.Add("x-goog-api-key", _apiKey);
                request.Content = JsonContent.Create(requestBody);
                return request;
            });

        response.EnsureSuccessStatusCode();

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync(cancellationToken));

        var candidates = document.RootElement.GetProperty("candidates");

        var parts = candidates[0]
            .GetProperty("content")
            .GetProperty("parts");

        var json = parts[0].GetProperty("text").GetString();

        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidOperationException(
                "Gemini Reviewer returned an empty response.");
        }

        var result = JsonSerializer.Deserialize<KanjiReviewResult>(
            json,
            new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

        if (result is null || result.KanjiId != kanjiId)
        {
            throw new InvalidOperationException(
                $"Invalid reviewer result for Kanji {kanjiId}.");
        }

        if (string.IsNullOrWhiteSpace(result.Reason))
        {
            throw new InvalidOperationException(
                $"Reviewer reason is missing for Kanji {kanjiId}.");
        }

        if (result.IsApproved &&
            result.SuggestedMeanings?.Count > 0)
        {
            throw new InvalidOperationException(
                "Approved review must not contain suggested corrections.");
        }

        if (!result.IsApproved &&
            (result.SuggestedMeanings is null ||
             result.SuggestedMeanings.Count == 0))
        {
            throw new InvalidOperationException(
                "Rejected review must contain suggested meanings.");
        }

        return result;
    }
}
