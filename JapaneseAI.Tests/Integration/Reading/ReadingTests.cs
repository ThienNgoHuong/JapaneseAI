using System.Text.Json;
using JapaneseAI.BLL.Services;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories;
using JapaneseAI.DAL.Repositories.Interfaces;
using JapaneseAI.ReadingImporter;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace JapaneseAI.Reading.Tests;
[Trait("Category", "Integration")]
public class ReadingTests
{
    private sealed class FakeRepository : IReadingRepository
    {
        public string Query = "";
        public Task<List<(ReadingSource Source, int Count)>> SourcesAsync(CancellationToken token) => Task.FromResult(new List<(ReadingSource, int)>());
        public Task<(List<ReadingArticle> Items, int Total)> SearchAsync(string source, string query, string length, int page, int size, CancellationToken token)
        {
            Query = query;
            return Task.FromResult((new List<ReadingArticle>(), 0));
        }

        public Task<ReadingArticle?> GetAsync(int id, CancellationToken token) => Task.FromResult<ReadingArticle?>(null);
        public Task<ReadingMedia?> MediaAsync(int id, CancellationToken token) => Task.FromResult<ReadingMedia?>(null);
    }

    [Theory]
    [InlineData("unknown", "", 1, 20)]
    [InlineData("", "unknown", 1, 20)]
    [InlineData("", "", 0, 20)]
    [InlineData("", "", 1, 51)]
    public async Task RejectsInvalidSearch(string source, string length, int page, int size) =>
        await Assert.ThrowsAsync<ArgumentException>(() => new ReadingService(new FakeRepository()).SearchAsync(source, "", length, page, size, default));
    [Fact]
    public async Task NormalizesQuery()
    {
        var repository = new FakeRepository();
        await new ReadingService(repository).SearchAsync(null, " e\u0301 ", null, 1, 20, default);
        Assert.Equal("é", repository.Query);
    }

    [Theory]
    [InlineData("../secrets.json")]
    [InlineData("wikipedia/../original.jpg")]
    [InlineData("C:/secrets.json")]
    [InlineData("wikipedia/abc/original.svg")]
    public void RejectsUnsafeStoragePaths(string key) =>
        Assert.Throws<InvalidDataException>(() => ReadingImportService.ResolveMediaPath(Path.GetTempPath(), key));
    [Fact]
    public void AllowsOnlyKnownRasterStoragePaths()
    {
        var key = "wikipedia/" + new string('a', 64) + "/original.jpg";
        Assert.EndsWith(Path.Combine(new string('a', 64), "original.jpg"), ReadingImportService.ResolveMediaPath(Path.GetTempPath(), key));
    }
}

[Trait("Category", "Integration")]
public sealed class ReadingDatabaseFactAttribute : FactAttribute
{
    public ReadingDatabaseFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("JAPANESEAI_TEST_CONNECTION")))
            Skip = "Set READING_TEST_CONNECTION to the isolated test database.";
    }
}

[Trait("Category", "Integration")]
public class ReadingDatabaseTests
{
    [ReadingDatabaseFact]
    public async Task ImportsIdempotentlyAndCanReplaceChangedArticleWithoutDuplicatingSections()
    {
        var root = Environment.GetEnvironmentVariable("READING_REPO_ROOT")!;
        var manifest = await ReadingImportService.ReadAsync(Path.Combine(root, "data/readings/manifest.json"), Path.Combine(root, "data/reading-media"));
        await using var db = new JapaneseAIDbContextFactory().CreateDbContext([]);
        Assert.NotNull(db.Model.FindEntityType(typeof(ReadingArticle)));
        await ReadingImportService.ImportAsync(db, manifest);
        var before = await db.ReadingSections.CountAsync();
        var again = await ReadingImportService.ImportAsync(db, manifest);
        Assert.Equal(new ImportResult(0, 0, manifest.Articles.Count), again);
        Assert.Equal(before, await db.ReadingSections.CountAsync());
        var repo = new ReadingRepository(db);
        var literalPercentCount = await db.ReadingArticles.CountAsync(a => a.Title.Contains("%") || a.Author.Contains("%"));
        Assert.Equal(literalPercentCount, (await repo.SearchAsync("", "%", "", 1, 20, default)).Total);
        var first = await repo.SearchAsync("", "", "", 1, 20, default);
        var second = await repo.SearchAsync("", "", "", 2, 20, default);
        Assert.Empty(first.Items.Select(i => i.Id).Intersect(second.Items.Select(i => i.Id)));
        Assert.Contains(first.Items, a => a.Media.Any(m => m.Status == "Downloaded"));
        var sourceKey = "integration-test-" + Guid.NewGuid();
        var sample = manifest.Articles[0] with
        {
            SourceKey = sourceKey,
            Title = "Integration fixture",
            ContentHash = new string('a', 64)
        };
        var temporary = manifest with
        {
            Articles = [sample]
        };
        try
        {
            Assert.Equal(1, (await ReadingImportService.ImportAsync(db, temporary)).Inserted);
            var changed = temporary with
            {
                Articles = [sample with
                {
                    Title = "Updated fixture",
                    ContentHash = new string ('b', 64)
                }

                ]
            };
            Assert.Equal(1, (await ReadingImportService.ImportAsync(db, changed)).Updated);
            db.ChangeTracker.Clear();
            var saved = await db.ReadingArticles.Include(a => a.Sections).SingleAsync(a => a.SourceKey == sourceKey);
            Assert.Equal("Updated fixture", saved.Title);
            Assert.Equal(sample.Sections.Count, saved.Sections.Count);
        }
        finally
        {
            db.ChangeTracker.Clear();
            await db.ReadingArticles.Where(a => a.SourceKey == sourceKey).ExecuteDeleteAsync();
        }
    }
}
