using JapaneseAI.BLL.DTOs.AiUsage;
using JapaneseAI.BLL.Services;
using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace JapaneseAI.Tests.Integration.Learning;
[Trait("Category", "Integration")]
public class AiUsagePersistenceTests
{
    [LearningPersistenceFact]
    public async Task SqlAggregatesAllRowsAndRespectsLocalDayAndFilters()
    {
        var connection = Environment.GetEnvironmentVariable("JAPANESEAI_TEST_CONNECTION")!;
        Assert.Equal("japanese_ai_test_db", new NpgsqlConnectionStringBuilder(connection).Database);
        var options = new DbContextOptionsBuilder<JapaneseAIDbContext>().UseNpgsql(connection).Options;
        var feature = "usage-fixture-" + Guid.NewGuid().ToString("N");
        await using var db = new JapaneseAIDbContext(options);
        try
        {
            var rows = Enumerable.Range(0, 1002).Select(n => new AiUsageEntry { RequestId = Guid.NewGuid(), Feature = feature, Model = "fixture", Status = n == 0 ? "Failed" : "Succeeded", InputTokens = 2, OutputTokens = 3, ThinkingTokens = 1, DurationMs = 100, CreatedAt = DateTimeOffset.Parse("2020-03-01T17:00:00Z") }).ToArray();
            db.AddRange(rows);
            db.Add(new AiUsageEntry { RequestId = Guid.NewGuid(), Feature = feature, Model = "fixture", Status = "Cancelled", CreatedAt = DateTimeOffset.Parse("2020-03-01T16:59:59Z") });
            await db.SaveChangesAsync();
            var service = new AiUsageService(new AiUsageRepository(options), TimeProvider.System, NullLogger<AiUsageService>.Instance);
            var result = await service.Query(new(new(2020, 3, 2), new(2020, 3, 2), Feature: feature), default);
            Assert.Equal(1002, result.Total);
            Assert.Equal(1001, result.Summary.Succeeded);
            Assert.Equal(1, result.Summary.Failed);
            Assert.Equal(2004, result.Summary.InputTokens);
            Assert.Equal(25, result.Items.Length);
            Assert.Null(result.Summary.ReportedCostUsd);
            Assert.Equal(1002, result.Summary.UnknownCosts);
            Assert.Equal("2020-03-02", Assert.Single(result.Series).Date);
            var next = await service.Query(new(new(2020, 3, 2), new(2020, 3, 2), Feature: feature, Page: 2), default);
            Assert.Empty(result.Items.Select(x => x.Id).Intersect(next.Items.Select(x => x.Id)));
            var month = await service.Query(new(new(2020, 3, 1), new(2020, 3, 31), Feature: feature, GroupBy: "month"), default);
            Assert.Equal(1003, month.Total);
            Assert.Single(month.Series);
            Assert.Equal(1, month.Summary.Cancelled);
        }
        finally
        {
            await db.Set<AiUsageEntry>().Where(x => x.Feature == feature).ExecuteDeleteAsync();
        }
    }
}
