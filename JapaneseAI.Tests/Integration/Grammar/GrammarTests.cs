using JapaneseAI.BLL.Services;
using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories;
using JapaneseAI.DAL.Repositories.Interfaces;
using JapaneseAI.GrammarImporter;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace JapaneseAI.Grammar.Tests;
[Trait("Category", "Integration")]
public class GrammarTests
{
    private sealed class FakeRepository : IGrammarRepository
    {
        public string LastQuery = "";
        public Task<Dictionary<int, int>> LevelsAsync(CancellationToken token = default) => Task.FromResult(new Dictionary<int, int> { [5] = 136 });
        public Task<(List<GrammarPoint> Items, int Total)> SearchAsync(int? level, string query, int page, int size, CancellationToken token = default)
        {
            LastQuery = query;
            return Task.FromResult((new List<GrammarPoint>(), 0));
        }

        public Task<GrammarPoint?> GetAsync(int id, CancellationToken token = default) => Task.FromResult<GrammarPoint?>(null);
    }

    [Theory]
    [InlineData(0, 1, 20)]
    [InlineData(6, 1, 20)]
    [InlineData(5, 0, 20)]
    [InlineData(5, 1, 51)]
    public async Task RejectsInvalidParameters(int level, int page, int size) =>
        await Assert.ThrowsAsync<ArgumentException>(() => new GrammarService(new FakeRepository()).SearchAsync(level, "", page, size));
    [Fact]
    public async Task NormalizesQueryAndReturnsAllLevels()
    {
        var repository = new FakeRepository();
        var service = new GrammarService(repository);
        await service.SearchAsync(5, "  e\u0301  ", 1, 20);
        Assert.Equal("é", repository.LastQuery);
        var levels = await service.LevelsAsync();
        Assert.Equal(new[] { 5, 4, 3, 2, 1 }, levels.Select(l => l.Level));
        Assert.Equal(0, levels.Single(l => l.Level == 1).Count);
        await Assert.ThrowsAsync<ArgumentException>(() => service.SearchAsync(5, new string('x', 101), 1, 20));
    }

    [Fact]
    public async Task ValidatesSourceAndPreservesDuplicateTitles()
    {
        var directory = Path.Combine(Path.GetTempPath(), "grammar-tests-" + Guid.NewGuid());
        Directory.CreateDirectory(directory);
        try
        {
            var json = "[{\"title\":\"Same\",\"short_explanation\":\"Short\",\"long_explanation\":\"Long\",\"formation\":\"Noun\",\"examples\":[{\"jp\":\"日本\",\"en\":\"Japan\"}]}]";
            for (var level = 1; level <= 5; level++)
                await File.WriteAllTextAsync(Path.Combine(directory, $"grammar_ja_N{level}_full_alphabetical_0001.json"), json);
            var snapshot = await GrammarImportService.ReadAsync(directory);
            Assert.Equal(5, snapshot.PointCount);
            Assert.Equal(5, snapshot.ExampleCount);
            Assert.Equal(snapshot.Revision, (await GrammarImportService.ReadAsync(directory)).Revision);
            await File.WriteAllTextAsync(Path.Combine(directory, "grammar_ja_N5_full_alphabetical_0001.json"), "[]");
            await Assert.ThrowsAsync<InvalidDataException>(() => GrammarImportService.ReadAsync(directory));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }
}

[Trait("Category", "Integration")]
public sealed class GrammarDatabaseFactAttribute : FactAttribute
{
    public GrammarDatabaseFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("JAPANESEAI_TEST_CONNECTION")))
            Skip = "Set GRAMMAR_TEST_CONNECTION to the isolated test database.";
    }
}

[Trait("Category", "Integration")]
public class GrammarDatabaseTests
{
    [GrammarDatabaseFact]
    public async Task ImportedSnapshotIsCompleteSearchableAndIdempotent()
    {
        // Factory enforces japanese_ai_test_db. No schema reset or legacy table writes.
        await using var db = new JapaneseAIDbContextFactory().CreateDbContext([]);
        Assert.Equal(828, await db.GrammarPoints.CountAsync());
        Assert.Equal(3310, await db.GrammarExamples.CountAsync());
        Assert.NotNull(db.Model.FindEntityType(typeof(GrammarPoint)));
        var repo = new GrammarRepository(db);
        var first = await repo.SearchAsync(5, "", 1, 20);
        var second = await repo.SearchAsync(5, "", 2, 20);
        Assert.Equal(136, first.Total);
        Assert.Empty(first.Items.Select(p => p.Id).Intersect(second.Items.Select(p => p.Id)));
        Assert.Equal(20, first.Items.Count);
        Assert.Equal(0, (await repo.SearchAsync(5, "%", 1, 20)).Total);
        var duplicates = await db.GrammarPoints.Where(g => g.JlptLevel == 3 && g.Title.Contains("～ように (〜you ni)")).ToListAsync();
        Assert.Equal(3, duplicates.Count);
        Assert.Equal(3, duplicates.Select(d => d.SourceKey).Distinct().Count());
        var snapshot = await GrammarImportService.ReadAsync(Environment.GetEnvironmentVariable("GRAMMAR_SOURCE_DIRECTORY")!);
        var result = await GrammarImportService.ImportAsync(db, snapshot);
        Assert.Equal(new GrammarImportResult(0, 828, 0), result);
        await Assert.ThrowsAsync<InvalidOperationException>(() => GrammarImportService.ImportAsync(db, snapshot with { Revision = "CHANGED" }));
        Assert.Equal(3310, await db.GrammarExamples.CountAsync());
    }
}
