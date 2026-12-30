using JapaneseAI.DAL.Entities;

namespace JapaneseAI.DAL.Repositories.Interfaces;
public sealed record AiUsageFilter(
    DateTimeOffset From,
    DateTimeOffset To,
    string? Provider,
    string? Model,
    string? Feature,
    string? Status,
    int Page,
    int PageSize,
    bool Monthly);
public sealed record AiUsageTotals(
    int Requests,
    int Succeeded,
    int Responses,
    int Failed,
    int Cancelled,
    int UnknownTokens,
    long InputTokens,
    long OutputTokens,
    long ThinkingTokens,
    long CachedTokens,
    double AverageDurationMs,
    decimal? ReportedCostUsd,
    decimal? EstimatedCostUsd,
    int UnknownCosts);
public sealed record AiUsageBucket(DateTime Date, int Requests, long InputTokens, long OutputTokens, long ThinkingTokens);
public sealed record AiUsagePage(
    AiUsageTotals Totals,
    AiUsageBucket[] Buckets,
    AiUsageEntry[] Items,
    int Total,
    string[] Providers,
    string[] Models,
    string[] Features,
    string[] Statuses);
public interface IAiUsageRepository
{
    Task Record(AiUsageEntry entry, CancellationToken ct);
    Task<AiUsagePage> Query(AiUsageFilter filter, CancellationToken ct);
}
