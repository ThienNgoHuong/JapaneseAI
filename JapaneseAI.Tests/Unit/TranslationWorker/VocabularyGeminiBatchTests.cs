using System.Net;
using System.Text.Json;
using JapaneseAI.TranslationWorker.Services;

namespace JapaneseAI.TranslationWorker.Tests;
[Trait("Category", "Unit")]
public class VocabularyGeminiBatchTests
{
    private static VocabularyTranslationSource[] Sources(int count) =>
        Enumerable.Range(1, count).Select(id => new VocabularyTranslationSource(id, id + 100, "word-" + id, "reading", ["meaning-" + id])).ToArray();
    private static string Result(params int[] ids) =>
        JsonSerializer.Serialize(new
        {
            results = ids.Select(id => new { senseId = id, vietnameseMeanings = new[] { "ngh\u0129a " + id } })
        });
    private static HttpResponseMessage Envelope(string text, string finishReason = "STOP") => new(HttpStatusCode.OK)
    {
        Content = new StringContent(JsonSerializer.Serialize(new
        {
            candidates = new[] { new { finishReason, content = new { parts = new[] { new { text } } } } }
        }))
    };
    private sealed class Handler(Func<int[], int, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<int[]> Batches { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Assert.DoesNotContain("secret", request.RequestUri!.ToString());
            Assert.Equal("secret", request.Headers.GetValues("x-goog-api-key").Single());
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token));
            var prompt = body.RootElement.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString()!;
            using var input = JsonDocument.Parse(prompt[(prompt.IndexOf("Input: ", StringComparison.Ordinal) + 7)..]);
            var ids = input.RootElement.EnumerateArray().Select(e => e.GetProperty("SenseId").GetInt32()).ToArray();
            Batches.Add(ids);
            return respond(ids, Batches.Count);
        }
    }

    [Theory]
    [InlineData(10)]
    [InlineData(20)]
    [InlineData(35)]
    [InlineData(50)]
    public async Task MultipleMeaningsUseOneRequestAndOutOfOrderResultsMapById(int count)
    {
        var handler = new Handler((ids, _) => Envelope(Result(ids.Reverse().ToArray())));
        using var http = new HttpClient(handler);
        var translator = new VocabularyGeminiBatchTranslator(http, "secret", "test", TimeSpan.Zero);
        var result = await translator.TranslateAsync(Sources(count), default);
        Assert.Equal(count, result.Count);
        Assert.Single(handler.Batches);
        Assert.Equal(1, translator.RequestCount);
        foreach (var id in Enumerable.Range(1, count))
            Assert.Equal(new[] { "ngh\u0129a " + id }, result[id]);
    }

    [Fact]
    public async Task OnlyMissingAndInvalidItemsAreRetried()
    {
        var handler = new Handler((ids, call) => Envelope(call == 1 ? "{\"results\":[{\"senseId\":1,\"vietnameseMeanings\":[\"mot\"]},{\"senseId\":3,\"vietnameseMeanings\":[]}]}" : Result(ids)));
        using var http = new HttpClient(handler);
        var result = await new VocabularyGeminiBatchTranslator(http, "secret", "test", TimeSpan.Zero).TranslateAsync(Sources(3), default);
        Assert.Equal(3, result.Count);
        Assert.Equal(new[] { 1, 2, 3 }, handler.Batches[0]);
        Assert.Equal(new[] { 2 }, handler.Batches[1]);
        Assert.Equal(new[] { 3 }, handler.Batches[2]);
    }

    [Theory]
    [InlineData("{\"results\":[{\"senseId\":99,\"vietnameseMeanings\":[\"x\"]}]}")]
    [InlineData("{\"results\":[{\"senseId\":1,\"vietnameseMeanings\":[\"x\"]},{\"senseId\":1,\"vietnameseMeanings\":[\"y\"]}]}")]
    [InlineData("{\"results\":[{\"senseId\":\"1\",\"vietnameseMeanings\":[\"x\"]}]}")]
    public void UnknownDuplicateAndWrongTypeIdsRejectEntireResponse(string json) =>
        Assert.Throws<InvalidDataException>(() => VocabularyGeminiBatchTranslator.Parse(json, [1, 2]));
    [Fact]
    public async Task TruncatedResponseIsRetriedInSmallerRequests()
    {
        var handler = new Handler((ids, call) => Envelope(Result(ids), call == 1 ? "MAX_TOKENS" : "STOP"));
        using var http = new HttpClient(handler);
        var result = await new VocabularyGeminiBatchTranslator(http, "secret", "test", TimeSpan.Zero).TranslateAsync(Sources(2), default);
        Assert.Equal(2, result.Count);
        Assert.Equal(new[] { 2, 1, 1 }, handler.Batches.Select(b => b.Length));
    }

    [Fact]
    public async Task ExhaustedHttpFailurePreservesValidItemsWithoutMultiplyingRequests()
    {
        var handler = new Handler((_, call) => call == 1 ? Envelope(Result(1)) : new(HttpStatusCode.Forbidden));
        using var http = new HttpClient(handler);
        var result = await new VocabularyGeminiBatchTranslator(http, "secret", "test", TimeSpan.Zero).TranslateAsync(Sources(2), default);
        Assert.Equal(new[] { 1 }, result.Keys);
        Assert.Equal(2, handler.Batches.Count);
    }

    [Fact]
    public async Task MalformedResponsesStopAfterBoundedRetries()
    {
        var handler = new Handler((_, _) => Envelope("not json"));
        using var http = new HttpClient(handler);
        var result = await new VocabularyGeminiBatchTranslator(http, "secret", "test", TimeSpan.Zero).TranslateAsync(Sources(2), default);
        Assert.Empty(result);
        Assert.Equal(5, handler.Batches.Count); // initial pair, two singles, final two singles
    }

    [Fact]
    public async Task CancellationSendsNoRequest()
    {
        var handler = new Handler((ids, _) => Envelope(Result(ids)));
        using var http = new HttpClient(handler);
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new VocabularyGeminiBatchTranslator(http, "secret", "test", TimeSpan.Zero).TranslateAsync(Sources(2), cancel.Token));
        Assert.Empty(handler.Batches);
    }

    [Fact]
    public void PayloadPackingRespectsItemAndByteBudgetsWithoutDroppingSources()
    {
        var sources = Sources(20);
        var batches = VocabularyGeminiBatchTranslator.Pack(sources, 10);
        Assert.Equal(new[] { 10, 10 }, batches.Select(b => b.Length));
        var small = VocabularyGeminiBatchTranslator.Pack(sources, 10, 200);
        Assert.True(small.Count > 2);
        Assert.Equal(sources.Select(s => s.SenseId), small.SelectMany(b => b).Select(s => s.SenseId));
        Assert.Throws<ArgumentException>(() => VocabularyGeminiBatchTranslator.Pack([sources[0], sources[0]], 10));
    }
}
