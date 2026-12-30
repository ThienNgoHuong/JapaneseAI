using System.Net;
using JapaneseAI.Api.Auth;
using JapaneseAI.BLL.DTOs.AiUsage;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.BLL.Services;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;

namespace JapaneseAI.Tests.Unit;
[Trait("Category", "Unit")]
public sealed class AuthEmailAndUsageTests
{
    [Theory]
    [InlineData("vi", "confirm-email", "Kích hoạt tài khoản", "24")]
    [InlineData("en", "confirm-email", "Activate my account", "24")]
    [InlineData("en", "reset-password", "Reset password", "1")]
    public void EmailIncludesCorrectActionExpiryAndPlainText(string language, string route, string action, string hours)
    {
        var c = AuthEmailTemplate.Build(route, "https://example.test/confirm?token=a&email=b", language, double.Parse(hours), true);
        Assert.Contains(action, c.Html);
        Assert.Contains("cid:ohlajapa-neko", c.Html);
        Assert.Contains("token=a&amp;email=b", c.Html);
        Assert.Contains(hours, c.Text);
        Assert.Contains("\nhttps://example.test/", c.Text);
        Assert.DoesNotContain("<script", c.Html);
        Assert.DoesNotContain("<form", c.Html);
    }

    [Fact]
    public void EmailRemainsUsefulWithoutImages()
    {
        var c = AuthEmailTemplate.Build("confirm-email", "https://example.test", "vi", 24, false);
        Assert.DoesNotContain("<img", c.Html);
        Assert.Contains("Kích hoạt tài khoản", c.Text);
    }

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.Parse("2026-12-24T18:00:00Z");
    }

    private sealed class Repository : IAiUsageRepository
    {
        public AiUsageFilter? Filter;
        public AiUsageEntry? Entry;
        public Task Record(AiUsageEntry entry, CancellationToken ct)
        {
            Entry = entry;
            return Task.CompletedTask;
        }

        public Task<AiUsagePage> Query(AiUsageFilter filter, CancellationToken ct)
        {
            Filter = filter;
            return Task.FromResult(new AiUsagePage(new(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, null, null, 0), [], [], 0, [], [], [], []));
        }
    }

    [Fact]
    public async Task ReportingRangeIncludesLastLocalDayAndDefaultsToCurrentMonth()
    {
        var r = new Repository();
        var s = new AiUsageService(r, new Clock(), NullLogger<AiUsageService>.Instance);
        var d = await s.Query(new(), default);
        Assert.Equal("2026-12-01", d.From);
        Assert.Equal("2026-12-25", d.To);
        Assert.Equal(DateTimeOffset.Parse("2026-11-30T17:00:00Z"), r.Filter!.From);
        Assert.Equal(DateTimeOffset.Parse("2026-12-25T17:00:00Z"), r.Filter.To);
        Assert.Equal("Asia/Ho_Chi_Minh", d.Timezone);
    }

    [Theory]
    [InlineData(0, "day")]
    [InlineData(1, "invalid")]
    public async Task InvalidPaginationAndGroupingAreRejectedBeforeQuery(int page, string group)
    {
        var r = new Repository();
        var s = new AiUsageService(r, new Clock(), NullLogger<AiUsageService>.Instance);
        await Assert.ThrowsAsync<ArgumentException>(() => s.Query(new(Page: page, GroupBy: group), default));
        Assert.Null(r.Filter);
    }

    [Fact]
    public async Task MissingCostsRemainUnknownAndMetadataDoesNotContainContent()
    {
        var r = new Repository();
        var s = new AiUsageService(r, new Clock(), NullLogger<AiUsageService>.Instance);
        await s.Record(new(Guid.NewGuid(), null, null, 1, "Dokkai", "model", "Failed", "InvalidJson", DateTimeOffset.UtcNow, 123, new(InputTokens: 12, OutputTokens: 34)));
        Assert.Equal(12L, r.Entry!.InputTokens);
        Assert.Equal("Unknown", r.Entry.CostSource);
        Assert.Null(r.Entry.CostUsd);
    }

    private sealed class Recorder : IAiUsageService
    {
        public List<AiCallRecord> Calls = [];
        public Task Record(AiCallRecord c, CancellationToken ct = default)
        {
            Calls.Add(c);
            return Task.CompletedTask;
        }

        public Task<AiUsageDashboard> Query(AiUsageQuery q, CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class Handler(string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
    }

    [Fact]
    public async Task IncompleteProviderResponseStillRecordsBilledTokens()
    {
        var r = new Recorder();
        using var client = new HttpClient(new Handler("""{"candidates":[{"finishReason":"MAX_TOKENS"}],"usageMetadata":{"promptTokenCount":8,"candidatesTokenCount":12,"thoughtsTokenCount":4}}"""));
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://example.test/models/fixture:generateContent");
        using var response = await AiHttpUsage.Send(client, request, r, "VocabularyTranslation", Guid.NewGuid(), 1, default);
        var call = Assert.Single(r.Calls);
        Assert.Equal("Failed", call.Status);
        Assert.Equal(8L, call.Usage!.InputTokens);
        Assert.Equal(12L, call.Usage.OutputTokens);
        Assert.Equal(4L, call.Usage.ThinkingTokens);
    }
}
