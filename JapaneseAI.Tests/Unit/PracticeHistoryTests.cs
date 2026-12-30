using System.Text.Json;
using JapaneseAI.BLL.Services;
using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.Tests.Unit;
public class PracticeHistoryTests
{
    [Fact]
    public async Task CombinesOwnerScopedMetadataAndPaginatesWithoutAnswerKeys()
    {
        await using var db = new JapaneseAIDbContext(new DbContextOptionsBuilder<JapaneseAIDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var owner = Guid.NewGuid();
        var other = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var article = new DokkaiArticle
        {
            OwnerId = other,
            Title = "Reading",
            Level = 3,
            ContentJson = "{\"questions\":[{}]}"
        };
        db.Add(article);
        db.Add(new DokkaiAttempt { OwnerId = owner, ArticleId = article.Id, AnswersJson = "[0]", CreatedAt = now, SubmittedAt = now, Score = 0 });
        db.Add(new DokkaiAttempt { OwnerId = other, ArticleId = article.Id, AnswersJson = "[null]", CreatedAt = now });
        db.Add(new QuizSession { OwnerId = owner, Status = "Active", QuestionsJson = "[{\"Answer\":null,\"Correct\":1}]", CreatedAt = now.AddMinutes(1) });
        db.Add(new QuizSession { OwnerId = other, Status = "Completed", QuestionsJson = "[]", CreatedAt = now });
        await db.SaveChangesAsync();
        var service = new PracticeHistoryService(new PracticeHistoryRepository(db));
        var page = await service.Get(owner, "all", "all", 1, 1, default);
        Assert.Equal(2, page.Total);
        Assert.Single(page.Items);
        Assert.Equal("quiz", page.Items[0].Kind);
        Assert.Null(page.Items[0].Score);
        Assert.Equal(1, page.Completed);
        Assert.Equal(1, page.InProgress);
        Assert.Single(page.Continue);
        var reading = await service.Get(owner, "dokkai", "Completed", 1, 10, default);
        Assert.Equal(0, Assert.Single(reading.Items).Score);
        Assert.DoesNotContain("Correct", JsonSerializer.Serialize(page));
        Assert.Equal(0, (await service.Get(Guid.NewGuid(), "all", "all", 1, 10, default)).Total);
    }
}
