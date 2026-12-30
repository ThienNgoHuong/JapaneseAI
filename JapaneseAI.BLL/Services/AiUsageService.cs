using JapaneseAI.BLL.DTOs.AiUsage;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.Extensions.Logging;

namespace JapaneseAI.BLL.Services;
public sealed class AiUsageService : IAiUsageService
{
    private readonly IAiUsageRepository _repository;
    private readonly TimeProvider _clock;
    private readonly ILogger<AiUsageService> _logger;
    public AiUsageService(IAiUsageRepository repository, TimeProvider clock, ILogger<AiUsageService> logger)
    {
        _repository = repository;
        _clock = clock;
        _logger = logger;
    }

    public async Task Record(AiCallRecord c, CancellationToken ct = default)
    {
        var u = c.Usage;
        var entry = new AiUsageEntry
        {
            RequestId = c.RequestId,
            JobId = c.JobId,
            OwnerId = c.OwnerId,
            Attempt = c.Attempt,
            Feature = c.Feature,
            Provider = u?.Provider ?? "Gemini",
            Model = u?.Model ?? c.Model,
            ProviderRequestId = u?.RequestId,
            Status = c.Status,
            ErrorCode = c.ErrorCode,
            HttpStatus = u?.HttpStatus,
            InputTokens = u?.InputTokens,
            OutputTokens = u?.OutputTokens,
            ThinkingTokens = u?.ThinkingTokens,
            CachedTokens = u?.CachedTokens,
            CostUsd = u?.CostUsd,
            CostSource = u?.CostSource ?? "Unknown",
            CreatedAt = c.StartedAt,
            DurationMs = Math.Max(0, c.DurationMs)
        };
        try
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limit.CancelAfter(TimeSpan.FromSeconds(10));
            await _repository.Record(entry, limit.Token);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            _logger.LogWarning("AI usage could not be persisted ({Type}, request {RequestId}); no request content logged.", e.GetType().Name, c.RequestId);
        }
    }

    public async Task<AiUsageDashboard> Query(AiUsageQuery q, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(_clock.GetUtcNow().ToOffset(TimeSpan.FromHours(7)).DateTime);
        var from = q.From ?? new DateOnly(today.Year, today.Month, 1);
        var to = q.To ?? today;
        if (to == DateOnly.MaxValue || from > to || to.DayNumber - from.DayNumber > 1095 || q.Page < 1 || q.Page > 100000 || q.PageSize is < 1 or > 100 || q.GroupBy is not ("day" or "month"))
            throw new ArgumentException("Invalid date range, grouping or pagination (maximum 3 years).");
        string? Clean(string? s) =>
            string.IsNullOrWhiteSpace(s) ? null : s.Length <= 200 ? s.Trim() : throw new ArgumentException("Filter too long.");
        var start = new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(7)).ToUniversalTime();
        var end = new DateTimeOffset(to.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(7)).ToUniversalTime();
        var p = await _repository.Query(new(start, end, Clean(q.Provider), Clean(q.Model), Clean(q.Feature), Clean(q.Status), q.Page, q.PageSize, q.GroupBy == "month"), ct);
        var s = p.Totals;
        return new("Asia/Ho_Chi_Minh", from.ToString("yyyy-MM-dd"), to.ToString("yyyy-MM-dd"), q.GroupBy, q.Page, q.PageSize, p.Total, new(s.Requests, s.Succeeded, s.Responses, s.Failed, s.Cancelled, s.UnknownTokens, s.InputTokens, s.OutputTokens, s.ThinkingTokens, s.CachedTokens, s.AverageDurationMs, s.ReportedCostUsd, s.EstimatedCostUsd, s.UnknownCosts), p.Buckets.Select(x => new AiUsagePoint(x.Date.ToString("yyyy-MM-dd"), x.Requests, x.InputTokens, x.OutputTokens, x.ThinkingTokens)).ToArray(), p.Items.Select(x => new AiUsageItem(x.Id, x.RequestId, x.JobId, x.Attempt, x.Feature, x.Provider, x.Model, x.ProviderRequestId, x.Status, x.ErrorCode, x.HttpStatus, x.InputTokens, x.OutputTokens, x.ThinkingTokens, x.CachedTokens, x.CostUsd, x.CostSource, x.CreatedAt, x.DurationMs)).ToArray(), p.Providers, p.Models, p.Features, p.Statuses);
    }
}
