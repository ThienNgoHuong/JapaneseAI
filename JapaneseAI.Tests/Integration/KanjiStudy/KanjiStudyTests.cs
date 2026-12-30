using JapaneseAI.BLL.Services;
using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories;
using JapaneseAI.DAL.Repositories.Interfaces;
using JapaneseAI.KanjiJlptImporter;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace JapaneseAI.KanjiStudy.Tests;
[Trait("Category", "Integration")]
public class KanjiStudyTests
{
    private sealed class FakeRepository : IKanjiStudyRepository
    {
        public (int Level, string Query, string Sort, int Offset, int Limit) Request;
        public List<Kanji> Items = [new()
        {
            Id = 42,
            Literal = "龘",
            JlptLevel = 5
        }

        ];
        public Task<KanjiStudyDatabasePage> PageAsync(int level, string query, string sort, int offset, int limit, CancellationToken token)
        {
            Request = (level, query, sort, offset, limit);
            return Task.FromResult(new KanjiStudyDatabasePage(Items, 5000, new()
            {
                [5] = 5000,
                [1] = 7000,
                [0] = 2
            }));
        }

        public Task<(List<Vocabulary> Items, bool HasMore)> VocabularyAsync(string literal, int offset, int limit, CancellationToken token) => Task.FromResult((new List<Vocabulary>(), false));
    }

    [Fact]
    public void PinnedSourceRemainsValidForTheSeparateImporter()
    {
        var catalog = new HanabiraKanjiCatalog();
        Assert.Equal(2211, catalog.Snapshot.Items.Count);
        var invalid = catalog.Snapshot with
        {
            Items = [.. catalog.Snapshot.Items.Skip(1), catalog.Snapshot.Items[1]]
        };
        Assert.Throws<InvalidDataException>(() => HanabiraKanjiCatalog.Validate(invalid));
    }

    [Fact]
    public async Task UsesDatabaseLevelsCountsAndCharactersOutsideHanabiraWithoutOffsetTruncation()
    {
        var repository = new FakeRepository();
        var page = await new KanjiStudyService(repository).PageAsync(5, null, "common", 3000, 200, default);
        Assert.Equal(3000, repository.Request.Offset);
        Assert.Equal(100, repository.Request.Limit);
        Assert.Equal("龘", Assert.Single(page.Items).Literal);
        Assert.True(page.HasMore);
        Assert.Equal(5000, page.Total);
        Assert.Equal(7000, page.Levels.Single(x => x.Level == 1).Count);
        Assert.Equal(2, page.Levels.Single(x => x.Level == 0).Count);
        Assert.DoesNotContain(new HanabiraKanjiCatalog().Snapshot.Items, x => x.Literal == "龘");
    }

    [Theory]
    [InlineData(" mặt trời ", "mặt trời")]
    [InlineData("ﾆﾁ", "ニチ")]
    [InlineData("one", "one")]
    public async Task NormalizesSearchBeforeQueryingTheDatabase(string query, string expected)
    {
        var repository = new FakeRepository();
        await new KanjiStudyService(repository).PageAsync(5, query, "common", 0, 80, default);
        Assert.Equal(expected, repository.Request.Query);
    }

    [Fact]
    public async Task SupportsUnclassifiedAndRejectsInvalidParameters()
    {
        var repository = new FakeRepository
        {
            Items = [new()
            {
                Id = 3,
                Literal = "丂",
                JlptLevel = null
            }

            ]
        };
        var service = new KanjiStudyService(repository);
        var page = await service.PageAsync(0, null, "strokes", 0, 80, default);
        Assert.Null(Assert.Single(page.Items).Kanji!.JlptLevel);
        Assert.Equal(0, repository.Request.Level);
        Assert.Equal("strokes", repository.Request.Sort);
        await Assert.ThrowsAsync<ArgumentException>(() => service.PageAsync(6, null, "common", 0, 80, default));
        await Assert.ThrowsAsync<ArgumentException>(() => service.PageAsync(-1, null, "common", 0, 80, default));
        await Assert.ThrowsAsync<ArgumentException>(() => service.VocabularyAsync("日月", 0, 10, default));
    }
}

[Trait("Category", "Integration")]
public sealed class KanjiDatabaseFactAttribute : FactAttribute
{
    public KanjiDatabaseFactAttribute()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("JAPANESEAI_TEST_CONNECTION")))
            Skip = "Requires isolated PostgreSQL test connection.";
    }
}

[Trait("Category", "Integration")]
public class KanjiDatabaseTests
{
    private static string Connection()
    {
        var value = Environment.GetEnvironmentVariable("JAPANESEAI_TEST_CONNECTION")!;
        if (new NpgsqlConnectionStringBuilder(value).Database != "japanese_ai_test_db")
            throw new InvalidOperationException("Test DB only");
        return value;
    }

    [KanjiDatabaseFact]
    public async Task DatabaseGridIncludesAllLevelsUnclassifiedAndStablePaginationAndEscapesSearch()
    {
        await using var db = new JapaneseAIDbContext(new DbContextOptionsBuilder<JapaneseAIDbContext>().UseNpgsql(Connection()).Options);
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TEMP TABLE "Kanjis" (LIKE public."Kanjis" INCLUDING ALL) ON COMMIT DROP;
            CREATE TEMP TABLE "KanjiReadings" (LIKE public."KanjiReadings" INCLUDING ALL) ON COMMIT DROP;
            CREATE TEMP TABLE "KanjiMeanings" (LIKE public."KanjiMeanings" INCLUDING ALL) ON COMMIT DROP;
            """);
        db.Kanjis.AddRange(new Kanji { Id = 1, Literal = "日", JlptLevel = 5, Frequency = 1, StrokeCount = 4, Readings = [new() { Id = 1, Type = "SinoVietnamese", Reading = "nhật" }, new() { Id = 2, Type = "On", Reading = "ニチ" }], Meanings = [new() { Id = 1, Language = "vie", Meaning = "mặt trời" }] }, new Kanji { Id = 2, Literal = "龘", JlptLevel = 5, StrokeCount = 48 }, new Kanji { Id = 3, Literal = "一", JlptLevel = 5, Frequency = 2, StrokeCount = 1 }, new Kanji { Id = 4, Literal = "丂", JlptLevel = null, StrokeCount = 2 }, new Kanji { Id = 5, Literal = "唖", JlptLevel = 1, StrokeCount = 10 }, new Kanji { Id = 6, Literal = "丶", JlptLevel = 7, StrokeCount = 1 });
        await db.SaveChangesAsync();
        var service = new KanjiStudyService(new KanjiStudyRepository(db));
        var first = await service.PageAsync(5, null, "common", 0, 2, default);
        Assert.Equal(6, first.Levels.Sum(x => x.Count));
        Assert.Equal(3, first.Total);
        Assert.True(first.HasMore);
        Assert.Equal(new[] { "日", "一" }, first.Items.Select(x => x.Literal));
        var rest = await service.PageAsync(5, null, "common", 2, 2, default);
        Assert.Equal("龘", Assert.Single(rest.Items).Literal);
        Assert.False(rest.HasMore);
        var unknown = await service.PageAsync(0, null, "common", 0, 80, default);
        Assert.Equal(2, unknown.Total);
        Assert.Contains(unknown.Items, x => x.Literal == "丂");
        Assert.Contains(unknown.Items, x => x.Literal == "丶");
        Assert.Equal("一", (await service.PageAsync(5, null, "strokes", 0, 80, default)).Items[0].Literal);
        foreach (var query in new[]
        {
            "NHẬT",
            "ﾆﾁ",
            "mặt trời"
        }

        )
            Assert.Equal("日", Assert.Single((await service.PageAsync(5, query, "common", 0, 80, default)).Items).Literal);
        foreach (var query in new[]
        {
            "%",
            "_",
            "\\"
        }

        )
            Assert.Empty((await service.PageAsync(5, query, "common", 0, 80, default)).Items);
        await tx.RollbackAsync();
    }

    [KanjiDatabaseFact]
    public async Task UpdatesOnlyMatchedJlptPreservesOtherDataIsIdempotentAndRollsBack()
    {
        await using var connection = new NpgsqlConnection(Connection());
        await connection.OpenAsync();
        await using var tx = await connection.BeginTransactionAsync();
        await using (var setup = new NpgsqlCommand("CREATE TEMP TABLE \"Kanjis\" (\"Id\" int,\"Literal\" text,\"JlptLevel\" int,\"Note\" text) ON COMMIT DROP; INSERT INTO \"Kanjis\" VALUES (1,'日',1,'keep'),(2,'一',NULL,'keep'),(3,'漢外',2,'keep'),(4,'月',5,'keep');", connection, tx))
            await setup.ExecuteNonQueryAsync();
        var catalog = new HanabiraKanjiCatalog();
        var plan = await JlptImport.PlanAsync(connection, tx, catalog, true);
        Assert.Equal(2, plan.Changes.Count);
        Assert.Equal(3, plan.Matched);
        Assert.Equal(1, plan.PreservedOutsideSource);
        await JlptImport.ApplyAsync(connection, tx, plan);
        Assert.Empty((await JlptImport.PlanAsync(connection, tx, catalog, true)).Changes);
        await using (var check = new NpgsqlCommand("SELECT count(*) FROM \"Kanjis\" WHERE \"Note\"='keep' AND ((\"Id\" IN (1,2,4) AND \"JlptLevel\"=5) OR (\"Id\"=3 AND \"JlptLevel\"=2))", connection, tx))
            Assert.Equal(4L, await check.ExecuteScalarAsync());
        await tx.RollbackAsync();
    }

    [KanjiDatabaseFact]
    public async Task RejectsConcurrentChangeInsteadOfOverwritingIt()
    {
        await using var connection = new NpgsqlConnection(Connection());
        await connection.OpenAsync();
        await using var tx = await connection.BeginTransactionAsync();
        await using (var setup = new NpgsqlCommand("CREATE TEMP TABLE \"Kanjis\" (\"Id\" int,\"Literal\" text,\"JlptLevel\" int) ON COMMIT DROP; INSERT INTO \"Kanjis\" VALUES (1,'日',1);", connection, tx))
            await setup.ExecuteNonQueryAsync();
        var plan = await JlptImport.PlanAsync(connection, tx, new(), false);
        await using (var change = new NpgsqlCommand("UPDATE \"Kanjis\" SET \"JlptLevel\"=2", connection, tx))
            await change.ExecuteNonQueryAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => JlptImport.ApplyAsync(connection, tx, plan));
        await tx.RollbackAsync();
    }

    [KanjiDatabaseFact]
    public async Task RelatedVocabularyIncludesSecondaryWrittenFormsAndStablePages()
    {
        await using var db = new JapaneseAIDbContext(new DbContextOptionsBuilder<JapaneseAIDbContext>().UseNpgsql(Connection()).Options);
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TEMP TABLE "Vocabularies" (LIKE public."Vocabularies" INCLUDING ALL) ON COMMIT DROP;
            CREATE TEMP TABLE "VocabularyReadings" (LIKE public."VocabularyReadings" INCLUDING ALL) ON COMMIT DROP;
            CREATE TEMP TABLE "VocabularyKanjiForms" (LIKE public."VocabularyKanjiForms" INCLUDING ALL) ON COMMIT DROP;
            CREATE TEMP TABLE "VocabularySenses" (LIKE public."VocabularySenses" INCLUDING ALL) ON COMMIT DROP;
            CREATE TEMP TABLE "VocabularyGlosses" (LIKE public."VocabularyGlosses" INCLUDING ALL) ON COMMIT DROP;
            """);
        db.Vocabularies.AddRange(new Vocabulary { Id = 1, Word = "ひ", Reading = "ひ", Meaning = "sun", JlptLevel = 5, KanjiForms = [new() { Id = 1, Text = "日", SortOrder = 0 }] }, new Vocabulary { Id = 2, Word = "日本", Reading = "にほん", Meaning = "Japan", JlptLevel = 5 }, new Vocabulary { Id = 3, Word = "月", Reading = "つき", Meaning = "moon" }, new Vocabulary { Id = 4, Word = "日本語", Reading = "にほんご", Meaning = "Japanese", JmdictEntryId = JmdictKanjiPriorities.For("日")[0] });
        await db.SaveChangesAsync();
        var repo = new KanjiStudyRepository(db);
        var page = await repo.VocabularyAsync("日", 0, 1, default);
        Assert.NotEmpty(page.Items);
        Assert.All(page.Items, v => Assert.True(v.Word.Contains("日") || v.KanjiForms.Any(f => f.Text.Contains("日"))));
        Assert.Equal(4, Assert.Single(page.Items).Id);
        Assert.True(page.HasMore);
        var next = await repo.VocabularyAsync("日", 1, 1, default);
        Assert.Equal(1, Assert.Single(next.Items).Id);
        Assert.True(next.HasMore);
        var last = await repo.VocabularyAsync("日", 2, 1, default);
        Assert.Equal(2, Assert.Single(last.Items).Id);
        Assert.False(last.HasMore);
        Assert.Empty(page.Items.Select(v => v.Id).Intersect(next.Items.Select(v => v.Id)));
        await transaction.RollbackAsync();
    }
}
