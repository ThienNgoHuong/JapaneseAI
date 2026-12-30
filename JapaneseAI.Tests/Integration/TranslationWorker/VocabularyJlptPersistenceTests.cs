using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories;
using JapaneseAI.Tests.Integration.Learning;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace JapaneseAI.Tests.Integration.TranslationWorker;
[Trait("Category", "Integration")]
public sealed class VocabularyJlptPersistenceTests
{
    [LearningPersistenceFact]
    public async Task AppliesOnlyMissingLevelsAndAuditIsTransactionalAndRetrySafe()
    {
        var connection = Environment.GetEnvironmentVariable("JAPANESEAI_TEST_CONNECTION")!;
        Assert.Equal("japanese_ai_test_db", new NpgsqlConnectionStringBuilder(connection).Database);
        await using var db = new JapaneseAIDbContext(new DbContextOptionsBuilder<JapaneseAIDbContext>().UseNpgsql(connection).Options);
        var prefix = "jlpt-fixture-" + Guid.NewGuid().ToString("N");
        var rows = new[]
        {
            new Vocabulary
            {
                Word = prefix + "a",
                Reading = "a",
                Meaning = "meaning a"
            },
            new Vocabulary
            {
                Word = prefix + "b",
                Reading = "b",
                Meaning = "meaning b",
                JlptLevel = 2
            },
            new Vocabulary
            {
                Word = prefix + "c",
                Reading = "c",
                Meaning = "meaning c",
                JlptLevel = 0
            }
        };
        db.AddRange(rows);
        await db.SaveChangesAsync();
        var ids = rows.Select(x => x.Id).ToArray();
        try
        {
            var repo = new VocabularyJlptRepository(db);
            var sources = rows.Select(x => new VocabularyJlptSource(x.Id, x.Word, x.Reading, [x.Meaning])).ToArray();
            var receipts = sources.Select(s => new VocabularyJlptReceipt(s, 5, s.Hash())).ToArray();
            var stale = sources[0] with
            {
                Reading = "stale reading"
            };
            Assert.Equal(0, await repo.ApplyAsync([new(stale, 5, stale.Hash())], "fixture", default));
            Assert.Equal(2, await repo.ApplyAsync(receipts, "fixture-model", default));
            Assert.Equal(0, await repo.ApplyAsync(receipts, "fixture-model", default));
            var saved = await db.Vocabularies.AsNoTracking().Where(x => ids.Contains(x.Id)).OrderBy(x => x.Id).ToListAsync();
            Assert.Equal(5, saved[0].JlptLevel);
            Assert.Equal(2, saved[1].JlptLevel);
            Assert.Equal(5, saved[2].JlptLevel);
            Assert.Equal(rows[0].Meaning, saved[0].Meaning);
            Assert.Equal(rows[0].Reading, saved[0].Reading);
            Assert.Equal(2, await db.AITranslationRecords.CountAsync(x => x.EntityType == "VocabularyJlpt" && ids.Contains(x.EntityId)));
            await Assert.ThrowsAsync<InvalidDataException>(() => repo.ApplyAsync([receipts[0] with { Level = 9 }], "fixture", default));
        }
        finally
        {
            db.ChangeTracker.Clear();
            await db.AITranslationRecords.Where(x => x.EntityType == "VocabularyJlpt" && ids.Contains(x.EntityId)).ExecuteDeleteAsync();
            await db.Vocabularies.Where(x => ids.Contains(x.Id)).ExecuteDeleteAsync();
        }
    }
}
