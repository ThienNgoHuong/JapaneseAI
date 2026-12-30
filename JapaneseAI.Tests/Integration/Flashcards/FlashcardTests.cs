using JapaneseAI.BLL.Services;
using JapaneseAI.DAL.Context;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace JapaneseAI.Flashcards.Tests;
[Trait("Category", "Integration")]
public class ValidationTests
{
    [Fact]
    public void CustomCardsRequireNoDictionaryEntryAndNormalizeUnicode()
    {
        var input = FlashcardService.Validate(new(Guid.NewGuid(), "  まだない言葉  ", "  Nghĩa riêng  ", SourceKind: "manual", SourceId: "arbitrary"));
        Assert.Equal("まだない言葉", input.Front);
        Assert.Equal("Nghĩa riêng", input.Back);
        Assert.Null(input.SourceId);
    }

    [Theory]
    [InlineData("reading", "javascript:alert(1)")]
    [InlineData("grammar", "-1")]
    [InlineData("kanji", "日月")]
    [InlineData("other", "1")]
    public void RejectsInvalidSources(string kind, string id) =>
        Assert.Throws<ArgumentException>(() => FlashcardService.Validate(new(Guid.NewGuid(), "x", "y", SourceKind: kind, SourceId: id)));
    [Fact]
    public void DedupeUsesSourceIdentityButAllowsDifferentGrammarExamples()
    {
        var a = FlashcardService.Validate(new(Guid.NewGuid(), "日本", "Japan", SourceKind: "vocabulary", SourceId: "1"));
        Assert.Equal(FlashcardService.Fingerprint(a), FlashcardService.Fingerprint(a with
        {
            Front = "custom title",
            Back = "own definition"
        }));
        var grammar = a with
        {
            SourceKind = "grammar"
        };
        Assert.NotEqual(FlashcardService.Fingerprint(grammar), FlashcardService.Fingerprint(grammar with
        {
            Front = "different sentence"
        }));
    }

    [Theory]
    [InlineData("", "meaning")]
    [InlineData("word", " ")]
    public void RejectsEmptyFaces(string front, string back) =>
        Assert.Throws<ArgumentException>(() => FlashcardService.Validate(new(Guid.NewGuid(), front, back)));
}

[Trait("Category", "Integration")]
public sealed class FlashcardsDatabaseFactAttribute : FactAttribute
{
    public FlashcardsDatabaseFactAttribute()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("JAPANESEAI_TEST_CONNECTION")))
            Skip = "Requires isolated test database.";
    }
}

[Trait("Category", "Integration")]
public class DatabaseTests
{
    private static JapaneseAIDbContext Db() => new JapaneseAIDbContextFactory().CreateDbContext([]);
    [FlashcardsDatabaseFact]
    public async Task PrivateDecksSnapshotsDedupeConcurrencySearchAndDeleteWorkTogether()
    {
        await using var db = Db();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var service = new FlashcardService(new JapaneseAI.DAL.Repositories.FlashcardRepository(db));
        var owner = Guid.NewGuid();
        var other = Guid.NewGuid();
        var deck = await service.SaveDeckAsync(owner, null, new("Công ty", "Riêng tư"), default);
        var second = await service.SaveDeckAsync(owner, null, new("Bộ khác", ""), default);
        var card = await service.SaveCardAsync(owner, null, new(deck.Id, "自分の言葉", "Nghĩa riêng", SourceKind: "reading", SourceId: "123", Example: "文脈です。", SourceLabel: "Bài đọc"), default);
        Assert.Empty(await service.ListAsync(other, default));
        await Assert.ThrowsAsync<FlashcardMissingException>(() => service.PageAsync(other, deck.Id, null, 0, 40, default));
        await Assert.ThrowsAsync<FlashcardMissingException>(() => service.SaveCardAsync(other, null, new(deck.Id, "x", "y"), default));
        await Assert.ThrowsAsync<FlashcardConflictException>(() => service.SaveCardAsync(owner, null, new(deck.Id, "自分の言葉", "Nghĩa khác", SourceKind: "reading", SourceId: "123"), default));
        var page = await service.PageAsync(owner, deck.Id, "Nghĩa", 0, 40, default);
        Assert.Single(page.Items);
        Assert.Equal("文脈です。", page.Items[0].Example);
        Assert.Empty((await service.PageAsync(owner, deck.Id, "%", 0, 40, default)).Items);
        await Assert.ThrowsAsync<FlashcardConflictException>(() => service.SaveCardAsync(owner, card.Id, new(deck.Id, "x", "y", Version: Guid.NewGuid()), default));
        card = await service.SaveCardAsync(owner, card.Id, new(second.Id, "変えた言葉", "Đã sửa", SourceKind: "manual", Version: card.Version), default);
        Assert.Empty((await service.PageAsync(owner, deck.Id, null, 0, 40, default)).Items);
        Assert.Single((await service.PageAsync(owner, second.Id, null, 0, 40, default)).Items);
        await Assert.ThrowsAsync<FlashcardMissingException>(() => service.DeleteCardAsync(other, card.Id, card.Version, default));
        var summary = (await service.ListAsync(owner, default)).Single(x => x.Id == second.Id);
        await service.DeleteDeckAsync(owner, second.Id, summary.Version, default);
        Assert.False(await db.Flashcards.AnyAsync(x => x.Id == card.Id));
        await transaction.RollbackAsync();
    }

    [FlashcardsDatabaseFact]
    public async Task LargeDecksHaveStablePagesAndCardsRemainIndependentOfSources()
    {
        await using var db = Db();
        await using var transaction = await db.Database.BeginTransactionAsync();
        var owner = Guid.NewGuid();
        var service = new FlashcardService(new JapaneseAI.DAL.Repositories.FlashcardRepository(db));
        var deck = await service.SaveDeckAsync(owner, null, new("Pagination", ""), default);
        for (var i = 0; i < 45; i++)
            await service.SaveCardAsync(owner, null, new(deck.Id, "言葉 " + i, "Meaning " + i), default);
        var first = await service.PageAsync(owner, deck.Id, null, 0, 40, default);
        var next = await service.PageAsync(owner, deck.Id, null, 40, 40, default);
        Assert.Equal(45, first.Total);
        Assert.Equal(40, first.Items.Count);
        Assert.Equal(5, next.Items.Count);
        Assert.True(first.HasMore);
        Assert.False(next.HasMore);
        Assert.Empty(first.Items.Select(x => x.Id).Intersect(next.Items.Select(x => x.Id)));
        Assert.Equal("Meaning 0", first.Items[0].Back);
        Assert.Null(first.Items[0].SourceId);
        await transaction.RollbackAsync();
    }
}
