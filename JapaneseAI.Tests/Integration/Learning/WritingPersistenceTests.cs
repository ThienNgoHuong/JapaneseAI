using JapaneseAI.BLL.DTOs.Learning;
using JapaneseAI.BLL.Services;
using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace JapaneseAI.Tests.Integration.Learning;
[Trait("Category", "Integration")]
public class WritingPersistenceTests
{
    [LearningPersistenceFact]
    public async Task ConcurrentRetriesStoreOneAttemptAndSurviveNewContext()
    {
        var connection = Environment.GetEnvironmentVariable("JAPANESEAI_TEST_CONNECTION")!;
        Assert.Equal("japanese_ai_test_db", new NpgsqlConnectionStringBuilder(connection).Database);
        var options = new DbContextOptionsBuilder<JapaneseAIDbContext>().UseNpgsql(connection).Options;
        var owner = Guid.NewGuid();
        var input = new WritingInput(Guid.NewGuid(), "kanji", "日", "free", 18, 4, 0);
        await using var setup = new JapaneseAIDbContext(options);
        var added = !await setup.Kanjis.AnyAsync(x => x.Literal == "日");
        var kanji = new Kanji
        {
            Literal = "日"
        };
        if (added)
        {
            setup.Add(kanji);
            await setup.SaveChangesAsync();
        }

        async Task Save()
        {
            await using var db = new JapaneseAIDbContext(options);
            await new WritingPracticeService(new WritingPracticeRepository(db), new StudyUnitOfWork(db), new LearningSettingsRepository(db), new StudyActivityRepository(db), TimeProvider.System).SaveAsync(owner, input, default);
        }

        try
        {
            await Task.WhenAll(Save(), Save());
            Assert.Equal(1, await setup.Set<WritingAttempt>().CountAsync(x => x.OwnerId == owner));
            Assert.Equal(1, await setup.Set<StudyActivity>().CountAsync(x => x.OwnerId == owner));
            var repo = new WritingPracticeRepository(setup);
            Assert.Equal(1, (await repo.ProgressAsync(owner, "kanji", DateOnly.FromDateTime(DateTime.UtcNow), default)).Attempts);
            Assert.Equal(0, (await repo.ProgressAsync(Guid.NewGuid(), null, DateOnly.FromDateTime(DateTime.UtcNow), default)).Attempts);
        }
        finally
        {
            setup.ChangeTracker.Clear();
            await setup.Set<WritingAttempt>().Where(x => x.OwnerId == owner).ExecuteDeleteAsync();
            await setup.Set<StudyActivity>().Where(x => x.OwnerId == owner).ExecuteDeleteAsync();
            await setup.Set<LearningSettings>().Where(x => x.OwnerId == owner).ExecuteDeleteAsync();
            if (added)
                await setup.Kanjis.Where(x => x.Id == kanji.Id).ExecuteDeleteAsync();
        }
    }
}
