using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.DAL.Repositories;
public sealed class AiUsageRepository : IAiUsageRepository
{
    private readonly DbContextOptions<JapaneseAIDbContext> _options;
    public AiUsageRepository(DbContextOptions<JapaneseAIDbContext> options)
    {
        _options = options;
    }

    public async Task Record(AiUsageEntry entry, CancellationToken ct)
    {
        // Independent context: telemetry must not commit/rollback the caller's tracked jobs or dictionary changes.
        await using var db = new JapaneseAIDbContext(_options);
        db.Add(entry);
        await db.SaveChangesAsync(ct);
    }

    public async Task<AiUsagePage> Query(AiUsageFilter f, CancellationToken ct)
    {
        await using var db = new JapaneseAIDbContext(_options);
        var all = db.Set<AiUsageEntry>().AsNoTracking();
        var q = all.Where(x => x.CreatedAt >= f.From && x.CreatedAt < f.To);
        if (f.Provider is not null)
            q = q.Where(x => x.Provider == f.Provider);
        if (f.Model is not null)
            q = q.Where(x => x.Model == f.Model);
        if (f.Feature is not null)
            q = q.Where(x => x.Feature == f.Feature);
        if (f.Status is not null)
            q = q.Where(x => x.Status == f.Status);
        var totals = await q.GroupBy(x => 1).Select(g => new AiUsageTotals(g.Count(), g.Count(x => x.Status == "Succeeded"), g.Count(x => x.Status == "ResponseReceived"), g.Count(x => x.Status == "Failed" || x.Status == "TimedOut"), g.Count(x => x.Status == "Cancelled"), g.Count(x => x.InputTokens == null || x.OutputTokens == null), g.Sum(x => x.InputTokens ?? 0), g.Sum(x => x.OutputTokens ?? 0), g.Sum(x => x.ThinkingTokens ?? 0), g.Sum(x => x.CachedTokens ?? 0), g.Average(x => (double)x.DurationMs), g.Count(x => x.CostSource == "ProviderReported" && x.CostUsd != null) > 0 ? g.Where(x => x.CostSource == "ProviderReported").Sum(x => x.CostUsd) : null, g.Count(x => x.CostSource == "Estimated" && x.CostUsd != null) > 0 ? g.Where(x => x.CostSource == "Estimated").Sum(x => x.CostUsd) : null, g.Count(x => x.CostUsd == null))).SingleOrDefaultAsync(ct) ?? new(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, null, null, 0);
        // Aggregate in PostgreSQL with an explicit timezone; avoid provider-dependent DateTimeOffset casts.
        var interval = f.Monthly ? "month" : "day";
        var buckets = await db.Database.SqlQuery<AiUsageBucket>($"""
    SELECT date_trunc({interval}, "CreatedAt" AT TIME ZONE 'Asia/Ho_Chi_Minh') AS "Date",
      count(*)::integer AS "Requests", coalesce(sum("InputTokens"),0)::bigint AS "InputTokens",
      coalesce(sum("OutputTokens"),0)::bigint AS "OutputTokens", coalesce(sum("ThinkingTokens"),0)::bigint AS "ThinkingTokens"
    FROM public."AiUsageEntries"
    WHERE "CreatedAt">={f.From} AND "CreatedAt"<{f.To}
      AND ({f.Provider}::text IS NULL OR "Provider"={f.Provider})
      AND ({f.Model}::text IS NULL OR "Model"={f.Model})
      AND ({f.Feature}::text IS NULL OR "Feature"={f.Feature})
      AND ({f.Status}::text IS NULL OR "Status"={f.Status})
    GROUP BY 1 ORDER BY 1
    """).ToArrayAsync(ct);
        var items = await q.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id).Skip((f.Page - 1) * f.PageSize).Take(f.PageSize).ToArrayAsync(ct);
        var providers = await all.Select(x => x.Provider).Distinct().OrderBy(x => x).ToArrayAsync(ct);
        var models = await all.Select(x => x.Model).Distinct().OrderBy(x => x).ToArrayAsync(ct);
        var features = await all.Select(x => x.Feature).Distinct().OrderBy(x => x).ToArrayAsync(ct);
        var statuses = await all.Select(x => x.Status).Distinct().OrderBy(x => x).ToArrayAsync(ct);
        return new(totals, buckets, items, totals.Requests, providers, models, features, statuses);
    }
}
