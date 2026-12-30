using JapaneseAI.BLL.DTOs.Learning;
using JapaneseAI.BLL.Services;
using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.Tests.Unit;
[Trait("Category", "Unit")]
public class WritingPracticeTests
{
    private static JapaneseAIDbContext Db() =>
        new(new DbContextOptionsBuilder<JapaneseAIDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private static WritingPracticeService Service(JapaneseAIDbContext db) =>
        new(new WritingPracticeRepository(db), new StudyUnitOfWork(db), new LearningSettingsRepository(db), new StudyActivityRepository(db), TimeProvider.System);
    [Fact]
    public async Task SaveIsIdempotentOwnedAndRecordsActivityWithoutSrsReviews()
    {
        await using var db = Db();
        db.Kanjis.Add(new()
        {
            Literal = "日"
        });
        await db.SaveChangesAsync();
        var service = Service(db);
        var owner = Guid.NewGuid();
        var input = new WritingInput(Guid.NewGuid(), "kanji", "日", "trace", 30, 4, 1);
        var first = await service.SaveAsync(owner, input, default);
        var second = await service.SaveAsync(owner, input, default);
        Assert.Equal(first.Id, second.Id);
        Assert.Single(await db.Set<WritingAttempt>().ToListAsync());
        Assert.Single(await db.Set<StudyActivity>().ToListAsync());
        Assert.Empty(await db.Set<SrsReview>().ToListAsync());
        Assert.Equal(1, (await service.ProgressAsync(owner, null, default)).Today);
        Assert.Equal(0, (await service.ProgressAsync(Guid.NewGuid(), null, default)).Attempts);
        Assert.Equal(0, (await service.ProgressAsync(owner, "hiragana", default)).Attempts);
        await Assert.ThrowsAsync<LearningConflictException>(() => service.SaveAsync(owner, input with { Hints = 2 }, default));
    }

    [Theory]
    [InlineData("kanji", "日日", "trace", 10, 1, 0)]
    [InlineData("latin", "a", "trace", 10, 1, 0)]
    [InlineData("kanji", "日", "other", 10, 1, 0)]
    [InlineData("kanji", "日", "free", -1, 1, 0)]
    [InlineData("kanji", "日", "trace", 10, 0, 0)]
    [InlineData("kanji", "日", "trace", 10, 1, -1)]
    public async Task RejectsInvalidInput(string script, string symbol, string mode, int seconds, int attempts, int hints)
    {
        await using var db = Db();
        await Assert.ThrowsAsync<ArgumentException>(() => Service(db).SaveAsync(Guid.NewGuid(), new(Guid.NewGuid(), script, symbol, mode, seconds, attempts, hints), default));
        Assert.Empty(await db.Set<WritingAttempt>().ToListAsync());
    }

    [Fact]
    public async Task RejectsWrongScriptAndEmptyOwner()
    {
        await using var db = Db();
        db.Kanjis.Add(new()
        {
            Literal = "日"
        });
        await db.SaveChangesAsync();
        var input = new WritingInput(Guid.NewGuid(), "hiragana", "日", "trace", 10, 1, 0);
        await Assert.ThrowsAsync<ArgumentException>(() => Service(db).SaveAsync(Guid.NewGuid(), input, default));
        await Assert.ThrowsAsync<ArgumentException>(() => Service(db).SaveAsync(Guid.Empty, input, default));
    }
}
