using System.Net;
using System.Text;
using System.Text.Json;
using JapaneseAI.TranslationWorker.Services;
using Xunit;

namespace JapaneseAI.TranslationWorker.Tests;

[Trait("Category","Unit")]
public sealed class KanjiValidatedReviewPipelineTests
{
    private sealed class FakeHandler : HttpMessageHandler
    {
        private readonly string _response;
        public int Calls { get; private set; }

        public FakeHandler(string response)
        {
            _response = response;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Calls++;

            return Task.FromResult(new HttpResponseMessage(
                HttpStatusCode.OK)
            {
                Content = new StringContent(
                    _response,
                    Encoding.UTF8,
                    "application/json")
            });
        }
    }

    private static string Envelope(string reviewText)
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
                            new { text = reviewText }
                        }
                    }
                }
            }
        });
    }

    private static string ReviewBody(
        int id = 6,
        string reason = "Các nghĩa phù hợp.")
    {
        return JsonSerializer.Serialize(new
        {
            KanjiId = id,
            IsApproved = true,
            Reason = reason,
            SuggestedMeanings = Array.Empty<string>()
        });
    }

    private static async Task<(int Calls, bool Approved)> RunAsync(
        string response)
    {
        var handler = new FakeHandler(Envelope(response));
        using var client = new HttpClient(handler);

        var reviewer = new KanjiTranslationReviewer(
            client, "fake-key", "gemini-fake-test");

        var result = await reviewer.ReviewValidatedAsync(
            6,
            "愛",
            "love; affection; favourite",
            new List<string>
            {
                "yêu", "tình yêu", "tình cảm", "ưa thích"
            });

        return (handler.Calls, result.IsApproved);
    }

    [Fact]
    public async Task ValidResponse_PassesValidatedPipeline()
    {
        var result = await RunAsync(ReviewBody());

        Assert.Equal(1, result.Calls);
        Assert.True(result.Approved);
    }

    [Fact]
    public async Task WrongKanjiId_IsRejected()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => RunAsync(ReviewBody(id: 999)));
    }

    [Fact]
    public async Task MissingReason_IsRejected()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => RunAsync(ReviewBody(reason: "")));
    }

    [Fact]
    public async Task MalformedJson_IsRejected()
    {
        await Assert.ThrowsAsync<JsonException>(
            () => RunAsync("{invalid-json"));
    }
}
