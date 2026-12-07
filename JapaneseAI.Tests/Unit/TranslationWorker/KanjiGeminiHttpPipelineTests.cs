using System.Net;
using System.Text;
using System.Text.Json;
using JapaneseAI.TranslationWorker.Models;
using JapaneseAI.TranslationWorker.Services;
using Xunit;

namespace JapaneseAI.TranslationWorker.Tests;

[Trait("Category","Unit")]
public sealed class KanjiGeminiHttpPipelineTests
{
    private sealed class FakeGeminiHandler : HttpMessageHandler
    {
        private readonly string _responseBody;

        public int CallCount { get; private set; }
        public string? RequestBody { get; private set; }
        public string? ApiKey { get; private set; }
        public Uri? RequestUri { get; private set; }
        public HttpMethod? RequestMethod { get; private set; }

        public FakeGeminiHandler(string responseBody)
        {
            _responseBody = responseBody;
        }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            CallCount++;
            RequestUri = request.RequestUri;
            RequestMethod = request.Method;

            ApiKey = request.Headers.TryGetValues(
                "x-goog-api-key", out var keys)
                ? keys.SingleOrDefault()
                : null;

            RequestBody = request.Content is null
                ? null
                : await request.Content.ReadAsStringAsync(
                    cancellationToken);

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    _responseBody,
                    Encoding.UTF8,
                    "application/json")
            };
        }
    }

    private static string ReviewJson(
        int kanjiId = 6,
        bool approved = true,
        string reason = "Các nghĩa tiếng Việt phù hợp.",
        bool suggestions = false)
    {
        return JsonSerializer.Serialize(new
        {
            KanjiId = kanjiId,
            IsApproved = approved,
            Reason = reason,
            SuggestedMeanings = suggestions
                ? new[] { "nghĩa cần sửa" }
                : Array.Empty<string>()
        });
    }

    private static string GeminiEnvelope(string responseText)
    {
        return JsonSerializer.Serialize(new
        {
            candidates = new[]
            {
                new
                {
                    content = new
                    {
                        parts = new[]
                        {
                            new { text = responseText }
                        }
                    }
                }
            }
        });
    }

    private static async Task<(
        KanjiTrustedReviewResult Result,
        FakeGeminiHandler Handler)> ExecuteAsync(string responseText)
    {
        var handler = new FakeGeminiHandler(
            GeminiEnvelope(responseText));

        using var httpClient = new HttpClient(handler);

        var reviewer = new KanjiTranslationReviewer(
            httpClient,
            "fake-api-key-for-tests-only",
            "gemini-fake-test");

        var result = await reviewer.ReviewWithProvenanceAsync(
            6,
            "愛",
            "love; affection; favourite",
            new List<string>
            {
                "yêu", "tình yêu", "tình cảm", "ưa thích"
            });

        return (result, handler);
    }

    private static async Task<TException> ExpectFailureAsync<TException>(
        string responseText)
        where TException : Exception
    {
        var handler = new FakeGeminiHandler(
            GeminiEnvelope(responseText));

        using var httpClient = new HttpClient(handler);

        var reviewer = new KanjiTranslationReviewer(
            httpClient,
            "fake-api-key-for-tests-only",
            "gemini-fake-test");

        var exception = await Assert.ThrowsAsync<TException>(
            () => reviewer.ReviewWithProvenanceAsync(
                6,
                "愛",
                "love; affection; favourite",
                new List<string> { "yêu", "tình yêu" }));

        Assert.Equal(1, handler.CallCount);
        return exception;
    }

    [Fact]
    public async Task ValidHttpResponse_CreatesConsistentReview()
    {
        var (result, handler) = await ExecuteAsync(
            ReviewJson());

        Assert.Equal(1, handler.CallCount);
        Assert.Equal(6, result.Review.KanjiId);
        Assert.True(result.Review.IsApproved);

        Assert.Equal("GeminiApi", result.Provenance.SourceType);
        Assert.Equal("Google", result.Provenance.Provider);
        Assert.Equal("gemini-fake-test", result.Provenance.Model);
        Assert.False(result.Provenance.IsSimulation);

        Assert.Equal(
            KanjiReviewResultHashHelper.Compute(result.Review),
            result.Provenance.ReviewResultHash);

        Assert.Empty(
            KanjiTrustedReviewIntegrityValidator.Validate(result));
    }

    [Fact]
    public async Task HttpRequest_UsesExpectedEndpointAndPayload()
    {
        var (_, handler) = await ExecuteAsync(ReviewJson());

        Assert.Equal(HttpMethod.Post, handler.RequestMethod);
        Assert.Equal(
            "https://generativelanguage.googleapis.com/v1beta/models/gemini-fake-test:generateContent",
            handler.RequestUri?.ToString());

        Assert.Equal(
            "fake-api-key-for-tests-only",
            handler.ApiKey);

        Assert.NotNull(handler.RequestBody);

        using var request = JsonDocument.Parse(
            handler.RequestBody!);

        var root = request.RootElement;

        Assert.Equal(
            "application/json",
            root.GetProperty("generationConfig")
                .GetProperty("responseMimeType")
                .GetString());

        var prompt = root.GetProperty("contents")[0]
            .GetProperty("parts")[0]
            .GetProperty("text")
            .GetString();

        Assert.Contains("愛", prompt);
        Assert.Contains("love", prompt);
    }

    [Theory]
    [InlineData(7, true, "Valid reason", false)]
    [InlineData(6, true, "", false)]
    [InlineData(6, true, "Valid reason", true)]
    [InlineData(6, false, "Need corrections", false)]
    public async Task InvalidReview_IsRejected(
        int kanjiId,
        bool approved,
        string reason,
        bool suggestions)
    {
        await ExpectFailureAsync<InvalidOperationException>(
            ReviewJson(kanjiId, approved, reason, suggestions));
    }

    [Fact]
    public async Task MalformedReviewJson_IsRejected()
    {
        await ExpectFailureAsync<JsonException>(
            "{invalid-json");
    }

    [Fact]
    public async Task EmptyReviewText_IsRejected()
    {
        await ExpectFailureAsync<InvalidOperationException>(
            "");
    }

    [Fact]
    public async Task ModifiedReviewAfterResponse_FailsIntegrity()
    {
        var (result, _) = await ExecuteAsync(ReviewJson());

        result.Review.Reason = "Nội dung đã bị thay đổi.";

        var errors =
            KanjiTrustedReviewIntegrityValidator.Validate(result);

        Assert.Contains(errors,
            error => error.Contains("ReviewResultHash"));
    }
}
