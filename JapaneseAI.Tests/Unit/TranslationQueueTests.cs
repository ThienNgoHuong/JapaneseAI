using JapaneseAI.BLL.Services;
using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.Tests.Unit;
[Trait("Category", "Unit")]
public class TranslationQueueTests
{
    [Fact]
    public async Task ShowsUnreviewedCompletedTranslationsWithoutAdmittingJlptOrChangingRows()
    {
        await using var db = new JapaneseAIDbContext(new DbContextOptionsBuilder<JapaneseAIDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.Kanjis.Add(new()
        {
            Id = 40,
            Literal = "日"
        });
        db.AITranslationRecords.AddRange(new AITranslationRecord { Id = 1, EntityType = "Kanji", EntityId = 40, Status = "Completed", ReviewStatus = "PendingReview", AIQualityStatus = "NotReviewed", TranslationJson = "[\"ngày\"]" }, new AITranslationRecord { Id = 2, EntityType = "VocabularySense", EntityId = 70, Status = "Completed", TranslationJson = "{\"VietnameseMeanings\":[\"từ\"]}" }, new AITranslationRecord { Id = 3, EntityType = "VocabularyJlpt", EntityId = 50, Status = "Completed" }, new AITranslationRecord { Id = 4, EntityType = "Kanji", EntityId = 41, Status = "Pending" });
        await db.SaveChangesAsync();
        var service = new TranslationQueueService(new TranslationQueueRepository(db));
        var page = await service.ListAsync("Kanji", 0, 25, default);
        Assert.Single(page.Items);
        Assert.Equal("日", page.Items[0].Title);
        Assert.Equal("NotReviewed", page.Items[0].AIQualityStatus);
        var detail = await service.DetailAsync(1, default);
        Assert.Equal(new[] { "ngày" }, detail.TranslatedVietnamese);
        Assert.False(detail.HasQualityEvidence);
        var vocab = await service.DetailAsync(2, default);
        Assert.Equal(new[] { "từ" }, vocab.TranslatedVietnamese);
        await Assert.ThrowsAsync<LearningMissingException>(() => service.DetailAsync(3, default));
        await Assert.ThrowsAsync<ArgumentException>(() => service.ListAsync("VocabularyJlpt", 0, 25, default));
        Assert.Equal(4, await db.AITranslationRecords.CountAsync());
        Assert.All(await db.AITranslationRecords.ToListAsync(), x => Assert.Equal("PendingReview", x.ReviewStatus));
    }
}
