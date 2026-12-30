using JapaneseAI.Tests.Support;
using JapaneseAI.BLL.DTOs.Learning;
using JapaneseAI.BLL.Services;
using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace JapaneseAI.Tests.Integration.Learning;
public sealed class LearningPersistenceFactAttribute : FactAttribute
{
    public LearningPersistenceFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("ENABLE_AI_REVIEW_TEST_WRITE") != "YES" || string.IsNullOrEmpty(Environment.GetEnvironmentVariable("JAPANESEAI_TEST_CONNECTION")))
            Skip = "Requires explicit test database write opt-in.";
    }
}

[Trait("Category", "Integration")]
public sealed class LearningPersistenceTests
{
    [LearningPersistenceFact]
    public async Task StudyTransactionRollsBackAfterAStoredChangeWhenOperationFails()
    {
        var connection = Environment.GetEnvironmentVariable("JAPANESEAI_TEST_CONNECTION")!;
        Assert.Equal("japanese_ai_test_db", new NpgsqlConnectionStringBuilder(connection).Database);
        await using var db = new JapaneseAIDbContext(new DbContextOptionsBuilder<JapaneseAIDbContext>().UseNpgsql(connection).Options);
        var owner = Guid.NewGuid();
        try
        {
            var unit = new StudyUnitOfWork(db);
            var repository = new NotebookRepository(db);
            await Assert.ThrowsAsync<InvalidOperationException>(() => unit.ExecuteAsync<bool>(owner, async () =>
            {
                repository.Add(new()
                {
                    OwnerId = owner,
                    Key = "rollback",
                    Word = "rollback"
                });
                await db.SaveChangesAsync();
                throw new InvalidOperationException("fixture failure");
            }, default));
            Assert.Equal(0, await db.Set<NotebookEntry>().CountAsync(x => x.OwnerId == owner));
        }
        finally
        {
            db.ChangeTracker.Clear();
            await db.Set<NotebookEntry>().Where(x => x.OwnerId == owner).ExecuteDeleteAsync();
        }
    }

    [LearningPersistenceFact]
    public async Task QuizWithUnclassifiedVocabularyIsStoredAndCanResume()
    {
        var connection = Environment.GetEnvironmentVariable("JAPANESEAI_TEST_CONNECTION")!;
        Assert.Equal("japanese_ai_test_db", new NpgsqlConnectionStringBuilder(connection).Database);
        var options = new DbContextOptionsBuilder<JapaneseAIDbContext>().UseNpgsql(connection).Options;
        var owner = Guid.NewGuid();
        var prefix = "quiz-fixture-" + owner.ToString("N");
        await using var setup = new JapaneseAIDbContext(options);
        var words = Enumerable.Range(0, 8).Select(i => new Vocabulary { Word = prefix + i, Reading = "reading" + i, Meaning = "meaning " + prefix + i, JlptLevel = null }).ToArray();
        setup.AddRange(words);
        await setup.SaveChangesAsync();
        try
        {
            Guid id;
            await using (var db = new JapaneseAIDbContext(options))
            {
                var service = new LearningTestClient(db, TimeProvider.System);
                var view = System.Text.Json.JsonSerializer.SerializeToElement(await service.StartQuiz(owner, new(Level: 0, Count: 5), default), new System.Text.Json.JsonSerializerOptions { PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase });
                id = view.GetProperty("id").GetGuid();
                Assert.Equal(5, view.GetProperty("questions").GetArrayLength());
                Assert.All(view.GetProperty("questions").EnumerateArray(), q => Assert.Equal(System.Text.Json.JsonValueKind.Null, q.GetProperty("correct").ValueKind));
            }

            await using (var db = new JapaneseAIDbContext(options))
            {
                var service = new LearningTestClient(db, TimeProvider.System);
                await service.GetQuiz(owner, id, default);
                Assert.Equal(1, await db.Set<QuizSession>().CountAsync(x => x.OwnerId == owner));
                await Assert.ThrowsAsync<LearningMissingException>(() => service.GetQuiz(Guid.NewGuid(), id, default));
            }
        }
        finally
        {
            setup.ChangeTracker.Clear();
            await setup.Set<QuizSession>().Where(x => x.OwnerId == owner).ExecuteDeleteAsync();
            await setup.Set<LearningSettings>().Where(x => x.OwnerId == owner).ExecuteDeleteAsync();
            var ids = words.Select(x => x.Id).ToArray();
            await setup.Vocabularies.Where(x => ids.Contains(x.Id)).ExecuteDeleteAsync();
        }
    }

    [LearningPersistenceFact]
    public async Task ConcurrentNotebookSaveAndSrsRetryRemainSingleOwnedRows()
    {
        var connection = Environment.GetEnvironmentVariable("JAPANESEAI_TEST_CONNECTION")!;
        Assert.Equal("japanese_ai_test_db", new NpgsqlConnectionStringBuilder(connection).Database);
        var options = new DbContextOptionsBuilder<JapaneseAIDbContext>().UseNpgsql(connection, x => x.MigrationsHistoryTable("__JapaneseAIMigrationsHistory")).Options;
        var owner = Guid.NewGuid();
        var cardId = Guid.NewGuid();
        var operation = Guid.NewGuid();
        Guid version;
        await using var setup = new JapaneseAIDbContext(options);
        var deck = new FlashcardDeck
        {
            OwnerId = owner,
            Name = "Learning test"
        };
        var card = new Flashcard
        {
            Id = cardId,
            Deck = deck,
            DeckId = deck.Id,
            Front = "日本",
            Back = "Japan",
            Fingerprint = Guid.NewGuid().ToString()
        };
        version = card.Version;
        setup.Add(card);
        await setup.SaveChangesAsync();
        async Task<object> SaveNotebook()
        {
            await using var db = new JapaneseAIDbContext(options);
            return await new LearningTestClient(db, TimeProvider.System).SaveNotebook(owner, null, new("私の語", Notes: "keep"), default);
        }

        async Task<object> Grade()
        {
            await using var db = new JapaneseAIDbContext(options);
            return await new LearningTestClient(db, TimeProvider.System).Grade(owner, new(operation, cardId, version, null, "Good"), default);
        }

        try
        {
            await Task.WhenAll(SaveNotebook(), SaveNotebook());
            await Task.WhenAll(Grade(), Grade());
            Assert.Equal(1, await setup.Set<NotebookEntry>().CountAsync(x => x.OwnerId == owner));
            Assert.Equal(1, await setup.Set<SrsReview>().CountAsync(x => x.OwnerId == owner));
            Assert.Equal(1, await setup.Set<StudyActivity>().CountAsync(x => x.OwnerId == owner));
            await using var other = new JapaneseAIDbContext(options);
            var service = new LearningTestClient(other, TimeProvider.System);
            await Assert.ThrowsAsync<LearningMissingException>(() => service.ChangeState(Guid.NewGuid(), cardId, new("pause", null), default));
        }
        finally
        {
            setup.ChangeTracker.Clear();
            await setup.Set<SrsReview>().Where(x => x.OwnerId == owner).ExecuteDeleteAsync();
            await setup.Set<SrsState>().Where(x => x.OwnerId == owner).ExecuteDeleteAsync();
            await setup.Set<StudyActivity>().Where(x => x.OwnerId == owner).ExecuteDeleteAsync();
            await setup.Set<NotebookEntry>().Where(x => x.OwnerId == owner).ExecuteDeleteAsync();
            await setup.Set<LearningSettings>().Where(x => x.OwnerId == owner).ExecuteDeleteAsync();
            await setup.FlashcardDecks.Where(x => x.OwnerId == owner).ExecuteDeleteAsync();
        }
    }
}
