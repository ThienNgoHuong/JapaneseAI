using System.Text.Json;
using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.TranslationWorker.Services;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace JapaneseAI.TranslationWorker.Tests;
[Trait("Category", "Integration")]
public sealed class VocabularyPostgresFactAttribute : FactAttribute
{
    public const string Setting = "JAPANESEAI_VOCABULARY_TEST_CONNECTION";
    public VocabularyPostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(Setting)))
            Skip = "Set JAPANESEAI_VOCABULARY_TEST_CONNECTION to japanese_ai_test_db for isolated commit tests.";
    }
}

[Trait("Category", "Integration")]
public class VocabularyTranslationPostgresTests
{
    [VocabularyPostgresFact]
    public async Task ApplyPersistsOnlyEligibleSensesAndRespectsCapAndResume()
    {
        await using var fixture = await Fixture.CreateAsync();
        var db = fixture.Db;
        var senses = fixture.Senses;
        // Snapshot before an English source edit, and before another process adds Vietnamese.
        var entries = senses.Select(s => fixture.Entry(s)).ToArray();
        senses[0].Glosses.Add(new()
        {
            Language = "vie",
            Meaning = "giữ nguyên",
            SortOrder = 0
        });
        senses[1].Glosses.Single().Meaning = "source changed after translation";
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        await fixture.ReportAsync(entries);
        Assert.Equal(0, await VocabularyTranslationCommand.ApplyAsync(db, fixture.Path, 1, default));
        Assert.Equal(1, await db.AITranslationRecords.CountAsync(a => a.EntityType == "VocabularySense" && fixture.Ids.Contains(a.EntityId)));
        Assert.Empty(await db.VocabularyGlosses.Where(g => g.VocabularySenseId == senses[3].Id && g.Language == "vie").ToListAsync());
        Assert.Equal(0, await VocabularyTranslationCommand.ApplyAsync(db, fixture.Path, 10, default));
        var before = await fixture.SnapshotAsync();
        Assert.Equal(0, await VocabularyTranslationCommand.ApplyAsync(db, fixture.Path, 10, default));
        Assert.Equal(before, await fixture.SnapshotAsync());
        Assert.Equal(new[] { "giữ nguyên" }, await db.VocabularyGlosses.Where(g => g.VocabularySenseId == senses[0].Id && g.Language == "vie").Select(g => g.Meaning).ToArrayAsync());
        Assert.False(await db.VocabularyGlosses.AnyAsync(g => g.VocabularySenseId == senses[1].Id && g.Language == "vie"));
        var audits = await db.AITranslationRecords.AsNoTracking().Where(a => a.EntityType == "VocabularySense" && fixture.Ids.Contains(a.EntityId)).ToListAsync();
        Assert.Equal(2, audits.Count);
        Assert.All(audits, a =>
        {
            Assert.Equal("Completed", a.Status);
            Assert.Equal("NotReviewed", a.AIQualityStatus);
            Assert.Equal("PendingReview", a.ReviewStatus);
            Assert.Equal(1, a.AttemptCount);
        });
        foreach (var sense in senses.Skip(2))
            Assert.Equal(new[] { "ngân hàng", "nhà băng" }, await db.VocabularyGlosses.Where(g => g.VocabularySenseId == sense.Id && g.Language == "vie").OrderBy(g => g.SortOrder).Select(g => g.Meaning).ToArrayAsync());
    }

    [VocabularyPostgresFact]
    public async Task DatabaseFailureRollsBackGlossesAndAuditTogether()
    {
        await using var fixture = await Fixture.CreateAsync();
        // PostgreSQL rejects this model beyond varchar(100), after glosses have been staged.
        await fixture.ReportAsync([fixture.Entry(fixture.Senses[0]) with { Model = new string('x', 101) }]);
        await Assert.ThrowsAsync<DbUpdateException>(() => VocabularyTranslationCommand.ApplyAsync(fixture.Db, fixture.Path, 1, default));
        fixture.Db.ChangeTracker.Clear();
        Assert.False(await fixture.Db.VocabularyGlosses.AnyAsync(g => fixture.Ids.Contains(g.VocabularySenseId) && g.Language == "vie"));
        Assert.False(await fixture.Db.AITranslationRecords.AnyAsync(a => a.EntityType == "VocabularySense" && fixture.Ids.Contains(a.EntityId)));
    }

    [VocabularyPostgresFact]
    public async Task CorruptReportFailsBeforeAnyWrite()
    {
        await using var fixture = await Fixture.CreateAsync();
        await fixture.ReportAsync([fixture.Entry(fixture.Senses[0]), fixture.Entry(fixture.Senses[1]) with { SourceHash = "bad" }]);
        await Assert.ThrowsAsync<InvalidDataException>(() => VocabularyTranslationCommand.ApplyAsync(fixture.Db, fixture.Path, 10, default));
        Assert.False(await fixture.Db.VocabularyGlosses.AnyAsync(g => fixture.Ids.Contains(g.VocabularySenseId) && g.Language == "vie"));
    }

    private sealed class Fixture : IAsyncDisposable
    {
        public required JapaneseAIDbContext Db
        {
            get; init;
        }
        public Vocabulary Word
        {
            get;
        } = new()
        {
            Word = "vocab-worker-test-" + Guid.NewGuid().ToString("N"),
            Reading = "ぎんこう",
            Meaning = "isolated test fixture"
        };
        public List<VocabularySense> Senses { get; } = [];
        public int[] Ids => Senses.Select(s => s.Id).ToArray();
        public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "vocab-test-" + Guid.NewGuid().ToString("N") + ".jsonl");

        public static async Task<Fixture> CreateAsync()
        {
            var connection = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable(VocabularyPostgresFactAttribute.Setting));
            Assert.Equal("japanese_ai_test_db", connection.Database);
            var fixture = new Fixture
            {
                Db = new(new DbContextOptionsBuilder<JapaneseAIDbContext>().UseNpgsql(connection.ConnectionString).Options)
            };
            try
            {
                await fixture.Db.Database.OpenConnectionAsync();
                using var check = fixture.Db.Database.GetDbConnection().CreateCommand();
                check.CommandText = "SELECT current_database()";
                Assert.Equal("japanese_ai_test_db", await check.ExecuteScalarAsync());
                for (var i = 0; i < 4; i++)
                    fixture.Senses.Add(new()
                    {
                        Vocabulary = fixture.Word,
                        Language = "eng",
                        Meaning = "bank",
                        Order = i,
                        Glosses = [new() { Language = "eng", Meaning = "bank", SortOrder = 0 }]
                    });
                fixture.Db.VocabularySenses.AddRange(fixture.Senses);
                await fixture.Db.SaveChangesAsync();
                Console.WriteLine($"TEST fixture vocabulary={fixture.Word.Id}; senses={string.Join(',', fixture.Ids)}; database=japanese_ai_test_db");
                return fixture;
            }
            catch
            {
                await fixture.DisposeAsync();
                throw;
            }
        }

        public VocabularyTranslationEntry Entry(VocabularySense sense)
        {
            var source = VocabularyTranslationPolicy.Source(sense)!;
            return new(source, VocabularyTranslationPolicy.Hash(source), ["ngân hàng", "nhà băng"], "test-model");
        }

        public Task ReportAsync(VocabularyTranslationEntry[] entries) => File.WriteAllLinesAsync(Path, entries.Select(e => JsonSerializer.Serialize(e)));
        public async Task<string> SnapshotAsync() =>
            JsonSerializer.Serialize(new
            {
                Glosses = await Db.VocabularyGlosses.AsNoTracking().Where(g => Ids.Contains(g.VocabularySenseId)).OrderBy(g => g.Id).Select(g => new { g.Id, g.VocabularySenseId, g.Language, g.Meaning, g.SortOrder }).ToArrayAsync(),
                Audits = await Db.AITranslationRecords.AsNoTracking().Where(a => a.EntityType == "VocabularySense" && Ids.Contains(a.EntityId)).OrderBy(a => a.Id).ToArrayAsync()
            });
        public async ValueTask DisposeAsync()
        {
            try
            {
                Db.ChangeTracker.Clear();
                if (Word.Id > 0)
                {
                    await using var tx = await Db.Database.BeginTransactionAsync();
                    var ids = Ids;
                    await Db.AITranslationRecords.Where(a => a.EntityType == "VocabularySense" && ids.Contains(a.EntityId)).ExecuteDeleteAsync();
                    await Db.Vocabularies.Where(v => v.Id == Word.Id && v.Word == Word.Word).ExecuteDeleteAsync();
                    await tx.CommitAsync();
                    Assert.False(await Db.VocabularySenses.AnyAsync(s => ids.Contains(s.Id)));
                    Assert.False(await Db.VocabularyGlosses.AnyAsync(g => ids.Contains(g.VocabularySenseId)));
                    Assert.False(await Db.Vocabularies.AnyAsync(v => v.Id == Word.Id));
                    Console.WriteLine($"CLEANED fixture vocabulary={Word.Id}");
                }
            }
            finally
            {
                await Db.DisposeAsync();
                if (File.Exists(Path))
                    File.Delete(Path);
            }
        }
    }
}
