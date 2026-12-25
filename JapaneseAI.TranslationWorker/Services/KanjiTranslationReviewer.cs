
using System.Net.Http.Json;
using System.Text.Json;
using JapaneseAI.TranslationWorker.Models;

namespace JapaneseAI.TranslationWorker.Services;

public sealed class KanjiTranslationReviewer
{
    private readonly HttpClient _httpClient;
    private readonly string _apiKey;
    private readonly string _model;
    private readonly JapaneseAI.BLL.Interfaces.IAiUsageService? _usage;

    public KanjiTranslationReviewer(
        HttpClient httpClient,
        string apiKey,
        string model, JapaneseAI.BLL.Interfaces.IAiUsageService? usage=null)
    {
        _httpClient = httpClient;
        _apiKey = apiKey;
        _model = model;
        _usage = usage;
    }


    public async Task<KanjiReviewResult> ReviewAsync(
        int kanjiId,
        string kanji,
        string englishMeanings,
        List<string> vietnameseMeanings,
        CancellationToken cancellationToken = default)
    {
        var trusted = await ReviewWithProvenanceAsync(
            kanjiId,
            kanji,
            englishMeanings,
            vietnameseMeanings,
            cancellationToken);

        return trusted.Review;
    }

    // The only supported application API for issuing an HTTP-pipeline
    // receipt. A receipt is not proof of Google's cryptographic identity.
    // Validates the receipt before returning a legacy review result.
    // The returned KanjiReviewResult is NOT a portable proof of provenance.
    public async Task<KanjiReviewResult> ReviewValidatedAsync(
        int kanjiId,
        string kanji,
        string englishMeanings,
        List<string> vietnameseMeanings,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(vietnameseMeanings);

        var snapshot = vietnameseMeanings.ToList();

        var receipt = await ReviewWithReceiptAsync(
            kanjiId,
            kanji,
            englishMeanings,
            snapshot,
            cancellationToken);

        var errors = KanjiGeminiReviewReceiptValidator.Validate(
            receipt,
            kanjiId,
            kanji,
            englishMeanings,
            snapshot);

        if (errors.Count > 0)
        {
            throw new InvalidOperationException(
                "Gemini review receipt validation failed: " +
                string.Join("; ", errors));
        }

        return receipt.TrustedReview.Review;
    }
    public Task<KanjiGeminiReviewReceipt> ReviewWithReceiptAsync(
        int kanjiId,
        string kanji,
        string englishMeanings,
        List<string> vietnameseMeanings,
        CancellationToken cancellationToken = default)
        => IssueReceiptAsync(kanjiId, kanji, englishMeanings, vietnameseMeanings, null, cancellationToken);

    public Task<KanjiGeminiReviewReceipt> ReviewWithReceiptAsync(
        int kanjiId,
        string kanji,
        IReadOnlyList<string> englishMeanings,
        List<string> vietnameseMeanings,
        CancellationToken cancellationToken = default)
    {
        var english = englishMeanings.ToArray();
        var vietnamese = vietnameseMeanings.ToList();
        var sourceHash = KanjiReviewHashHelper.Compute(kanji, english, vietnamese);
        return IssueReceiptAsync(
            kanjiId, kanji, string.Join("; ", english), vietnamese, sourceHash, cancellationToken);
    }

    private async Task<KanjiGeminiReviewReceipt> IssueReceiptAsync(
        int kanjiId,
        string kanji,
        string englishMeanings,
        List<string> vietnameseMeanings,
        string? sourceHash,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(vietnameseMeanings);

        // Snapshot the source before any asynchronous HTTP operation.
        var meaningsSnapshot = vietnameseMeanings.ToList();

        var inputHash = KanjiGeminiReviewInputHashHelper.Compute(
            kanjiId,
            kanji,
            englishMeanings,
            meaningsSnapshot);

        var trusted = await ReviewWithProvenanceAsync(
            kanjiId,
            kanji,
            englishMeanings,
            meaningsSnapshot,
            cancellationToken);

        var errors =
            KanjiTrustedReviewIntegrityValidator.Validate(trusted);

        if (errors.Count > 0 ||
            trusted.Review.KanjiId != kanjiId)
        {
            throw new InvalidOperationException(
                "Gemini pipeline review validation failed: " +
                string.Join("; ", errors));
        }

        var reviewHash =
            KanjiReviewResultHashHelper.Compute(trusted.Review);

        return new KanjiGeminiReviewReceipt(
            trusted,
            kanjiId,
            inputHash,
            reviewHash,
            sourceHash);
    }
    public async Task<KanjiTrustedReviewResult> ReviewWithProvenanceAsync(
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
            }, cancellationToken:cancellationToken, usage:_usage, feature:"KanjiReview");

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



        var reviewResultHash =
            KanjiReviewResultHashHelper.Compute(result);

        var provenance = new KanjiAIReviewProvenance
        {
            SourceType = "GeminiApi",
            Provider = "Google",
            Model = _model,
            ExecutionId = Guid.NewGuid().ToString("D"),
            ExecutedAtUtc = DateTime.UtcNow,
            IsSimulation = false,
            ReviewResultHash = reviewResultHash
        };


        var provenanceErrors =
            KanjiAIReviewProvenanceValidator.Validate(provenance);


        if (!string.Equals(
                provenance.ReviewResultHash,
                KanjiReviewResultHashHelper.Compute(result),
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Gemini review result hash mismatch for Kanji {kanjiId}.");
        }


        if (provenanceErrors.Count > 0)
        {
            throw new InvalidOperationException(
                "Invalid Gemini review provenance: " +
                string.Join("; ", provenanceErrors));
        }

        var trusted = new KanjiTrustedReviewResult
        {
            Review = result,
            Provenance = provenance
        };

        var integrityErrors =
            KanjiTrustedReviewIntegrityValidator.Validate(trusted);

        if (integrityErrors.Count > 0)
        {
            throw new InvalidOperationException(
                "Gemini review integrity validation failed: " +
                string.Join("; ", integrityErrors));
        }

        return trusted;

    }
}
