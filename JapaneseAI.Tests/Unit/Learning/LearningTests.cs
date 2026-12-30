using JapaneseAI.Tests.Support;
using JapaneseAI.BLL.DTOs.Learning;
using System.Text.Json;
using JapaneseAI.BLL.Services;
using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.Tests.Unit.Learning;
[Trait("Category", "Unit")]
public sealed class LearningTests : IDisposable
{
    private readonly JapaneseAIDbContext db = new(new DbContextOptionsBuilder<JapaneseAIDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private readonly Guid owner = Guid.NewGuid();
    private readonly FrozenClock clock = new();
    private LearningTestClient Service => new(db, clock);

    private static JsonElement Json(object x) =>
        JsonSerializer.SerializeToElement(x, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
    private Flashcard Card(Guid? user = null)
    {
        var deck = new FlashcardDeck
        {
            OwnerId = user ?? owner,
            Name = "Test"
        };
        var card = new Flashcard
        {
            Deck = deck,
            DeckId = deck.Id,
            Front = "日本",
            Back = "Japan",
            CreatedAt = clock.GetUtcNow(),
            Fingerprint = Guid.NewGuid().ToString()
        };
        db.Add(card);
        db.SaveChanges();
        return card;
    }

    public void Dispose() => db.Dispose();
    [Theory]
    [InlineData("New", 0, "Again", "Learning", 0, 60)]
    [InlineData("Learning", 0, "Hard", "Learning", 0, 600)]
    [InlineData("New", 0, "Good", "Review", 1, 86400)]
    [InlineData("New", 0, "Easy", "Review", 4, 345600)]
    [InlineData("Review", 10, "Again", "Relearning", 1, 600)]
    [InlineData("Review", 10, "Hard", "Review", 12, 1036800)]
    [InlineData("Review", 10, "Good", "Review", 20, 1728000)]
    [InlineData("Review", 200, "Easy", "Review", 365, 31536000)]
    public void ScheduleIsDeterministic(string stage, int interval, string grade, string next, int days, int seconds)
    {
        var result = SimpleSrs.Next(stage, interval, grade);
        Assert.Equal(next, result.Stage);
        Assert.Equal(days, result.IntervalDays);
        Assert.Equal(seconds, result.Delay.TotalSeconds);
    }

    [Fact]
    public async Task DefaultSettingsCanBeSavedWithoutPriorWrite()
    {
        var s = (LearningSettingsDto)await Service.Settings(owner, default);
        await Service.SaveSettings(owner, new(30, 5, "Asia/Ho_Chi_Minh", s.Version), default);
        Assert.Equal(5, ((LearningSettingsDto)await Service.Settings(owner, default)).NewCardsPerDay);
    }

    [Fact]
    public async Task NotebookDeduplicatesAndUpdatesPersonalFieldsPreservingDictionaryMeaning()
    {
        var vocab = new Vocabulary { Word = "食べる", Reading = "たべる", Meaning = "to eat", JlptLevel = 5, JmdictEntryId = 500001 };
        vocab.Senses.Add(new VocabularySense { Meaning = "ăn", Language = "vie" });
        db.Add(vocab);
        await db.SaveChangesAsync();

        var saved = (NotebookEntryDto)await Service.SaveNotebook(owner, null, new("ignored", Kind: "vocabulary", SourceId: vocab.Id.ToString(), Notes: "mine", Context: "ctx1", Status: "Learning"), default);
        Assert.Equal("食べる", saved.Word);
        Assert.Equal("たべる", saved.Reading);
        Assert.Equal("ăn", saved.Vietnamese);
        Assert.Equal("to eat", saved.English);

        var updated = (NotebookEntryDto)await Service.SaveNotebook(owner, null, new("tampered", Reading: "tampered", Vietnamese: "tampered", English: "tampered", Kind: "vocabulary", SourceId: vocab.Id.ToString(), Notes: "updated note", Context: "ctx2", Status: "Known"), default);
        Assert.Equal(saved.Id, updated.Id);
        Assert.Equal("食べる", updated.Word);
        Assert.Equal("たべる", updated.Reading);
        Assert.Equal("ăn", updated.Vietnamese);
        Assert.Equal("to eat", updated.English);
        Assert.Equal("updated note", updated.Notes);
        Assert.Equal("ctx2", updated.Context);
        Assert.Equal("Known", updated.Status);
        Assert.Single(await db.Set<NotebookEntry>().ToListAsync());
        await Assert.ThrowsAsync<LearningMissingException>(() => Service.DeleteNotebook(Guid.NewGuid(), saved.Id, updated.Version, default));
        await Assert.ThrowsAsync<LearningConflictException>(() => Service.SaveNotebook(owner, saved.Id, new("食べる", Kind: "vocabulary", SourceId: vocab.Id.ToString(), Version: Guid.NewGuid()), default));
    }

    [Fact]
    public async Task LongManualWordUsesBoundedDedupeKey()
    {
        await Service.SaveNotebook(owner, null, new(new string('あ', 300)), default);
        Assert.True((await db.Set<NotebookEntry>().SingleAsync()).Key.Length < 100);
    }

    [Fact]
    public async Task GradeRetriesAreIdempotentAndForeignCardsAreHidden()
    {
        var card = Card();
        var request = new GradeInput(Guid.NewGuid(), card.Id, card.Version, null, "Good");
        var first = (SrsReviewDto)await Service.Grade(owner, request, default);
        var again = (SrsReviewDto)await Service.Grade(owner, request, default);
        Assert.Equal(first.DueAt, again.DueAt);
        Assert.Single(await db.Set<SrsReview>().ToListAsync());
        Assert.Single(await db.Set<StudyActivity>().ToListAsync());
        await Assert.ThrowsAsync<LearningMissingException>(() => Service.Grade(Guid.NewGuid(), request with { OperationId = Guid.NewGuid() }, default));
        await Assert.ThrowsAsync<LearningConflictException>(() => Service.Grade(owner, request with { OperationId = Guid.NewGuid() }, default));
    }

    [Fact]
    public async Task DailyNewLimitDoesNotCapDueReviews()
    {
        var card = Card();
        db.Add(new LearningSettings { OwnerId = owner, NewCardsPerDay = 0 });
        db.Add(new SrsState { OwnerId = owner, CardId = card.Id, Stage = "Review", DueAt = clock.GetUtcNow().AddDays(-1), IntervalDays = 4 });
        Card();
        await db.SaveChangesAsync();
        var q = Json(await Service.ReviewQueue(owner, null, default));
        Assert.Equal(1, q.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task PausingAndResettingKeepReviewHistory()
    {
        var card = Card();
        await Service.Grade(owner, new(Guid.NewGuid(), card.Id, card.Version, null, "Good"), default);
        var state = await db.Set<SrsState>().SingleAsync();
        await Service.ChangeState(owner, card.Id, new("pause", state.Version), default);
        var paused = await db.Set<SrsState>().SingleAsync();
        Assert.True(paused.Paused);
        await Service.ChangeState(owner, card.Id, new("reset", paused.Version), default);
        Assert.Single(await db.Set<SrsReview>().ToListAsync());
        Assert.Equal("New", (await db.Set<SrsState>().SingleAsync()).Stage);
    }

    [Fact]
    public async Task ReadingOnlyCompletesExplicitlyAndActivityIsOncePerCycle()
    {
        var article = new ReadingArticle
        {
            Title = "test",
            Revision = "r1",
            Source = new()
            {
                Key = "test",
                Name = "Test"
            },
            Sections = [new()
            {
                BlocksJson = "[{\"kind\":\"paragraph\"}]"
            }

            ]
        };
        db.Add(article);
        await db.SaveChangesAsync();
        var a = (PersonalReadingDto)await Service.SaveReading(owner, article.Id, new(SectionId: article.Sections[0].Id, Progress: 99, Revision: "r1"), default);
        Assert.Equal("InProgress", a.Status);
        Assert.Empty(await db.Set<StudyActivity>().ToListAsync());
        var b = (PersonalReadingDto)await Service.SaveReading(owner, article.Id, new(Action: "complete", Version: a.Version), default);
        var c = (PersonalReadingDto)await Service.SaveReading(owner, article.Id, new(Action: "complete", Version: b.Version), default);
        Assert.Single(await db.Set<StudyActivity>().ToListAsync());
        var restart = (PersonalReadingDto)await Service.SaveReading(owner, article.Id, new(Action: "restart", Version: c.Version), default);
        Assert.Equal(0, restart.MaxProgress);
        Assert.Equal(1, restart.Cycle);
        await Service.SaveReading(owner, article.Id, new(Action: "complete", Version: restart.Version), default);
        Assert.Equal(2, await db.Set<StudyActivity>().CountAsync());
    }

    [Fact]
    public async Task InvalidArticleAnchorAndStaleVersionAreRejected()
    {
        var article = new ReadingArticle
        {
            Title = "a",
            Revision = "r",
            Source = new()
            {
                Key = "test"
            }
        };
        db.Add(article);
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<ArgumentException>(() => Service.SaveReading(owner, article.Id, new(SectionId: 999), default));
        var a = (PersonalReadingDto)await Service.SaveReading(owner, article.Id, new(Bookmarked: true), default);
        await Assert.ThrowsAsync<LearningConflictException>(() => Service.SaveReading(owner, article.Id, new(Bookmarked: false, Version: Guid.NewGuid()), default));
        Assert.Equal(a.Version, (await db.Set<PersonalReading>().SingleAsync()).Version);
    }

    [Fact]
    public async Task QuizHidesAnswersLocksChoiceAndDoesNotAffectSrs()
    {
        for (var i = 0; i < 8; i++)
            db.Add(new Vocabulary { Word = "word" + i, Reading = "reading" + i, Meaning = "meaning" + i, JlptLevel = 5, JmdictEntryId = 100000 + i });
        await db.SaveChangesAsync();
        var view = Json(await Service.StartQuiz(owner, new(Count: 5), default));
        var id = view.GetProperty("id").GetGuid();
        Assert.All(view.GetProperty("questions").EnumerateArray(), q => Assert.Equal(JsonValueKind.Null, q.GetProperty("correct").ValueKind));
        var operation = Guid.NewGuid();
        var version = view.GetProperty("version").GetGuid();
        var answer = new QuizAnswer(operation, 0, 0, version);
        var first = Json(await Service.AnswerQuiz(owner, id, answer, default));
        Assert.Equal(first.ToString(), Json(await Service.AnswerQuiz(owner, id, answer, default)).ToString());
        Assert.NotEqual(JsonValueKind.Null, first.GetProperty("questions")[0].GetProperty("correct").ValueKind);
        await Assert.ThrowsAsync<ArgumentException>(() => Service.AnswerQuiz(owner, id, new(Guid.NewGuid(), 0, 1, first.GetProperty("version").GetGuid()), default));
        await Assert.ThrowsAsync<LearningMissingException>(() => Service.GetQuiz(Guid.NewGuid(), id, default));
        for (var i = 1; i < 5; i++)
        {
            first = Json(await Service.AnswerQuiz(owner, id, new(Guid.NewGuid(), i, 0, first.GetProperty("version").GetGuid()), default));
        }

        Assert.Equal("Completed", first.GetProperty("status").GetString());
        Assert.Empty(await db.Set<SrsState>().ToListAsync());
        Assert.Single(await db.Set<StudyActivity>().ToListAsync());
    }

    [Fact]
    public async Task QuizReportsInsufficientPoolBeforeCreatingSession()
    {
        var result = Json(await Service.StartQuiz(owner, new(Count: 5), default));
        Assert.Equal(0, result.GetProperty("available").GetInt32());
        Assert.Empty(await db.Set<QuizSession>().ToListAsync());
    }

    [Fact]
    public async Task LocalDatesSurviveTimezoneChanges()
    {
        var card = Card();
        clock.Now = DateTimeOffset.UtcNow.Date.AddHours(18);
        await Service.Grade(owner, new(Guid.NewGuid(), card.Id, card.Version, null, "Good"), default);
        var review = await db.Set<SrsReview>().SingleAsync();
        var original = review.LocalDate;
        var settings = (LearningSettingsDto)await Service.Settings(owner, default);
        await Service.SaveSettings(owner, new(20, 20, "UTC", settings.Version), default);
        Assert.Equal(original, (await db.Set<SrsReview>().SingleAsync()).LocalDate);
        Assert.Equal(DateOnly.FromDateTime(clock.Now.UtcDateTime.AddHours(7)), original);
    }

    [Fact]
    public async Task GradeFromAnotherDeckIsAllowedWithinTheSharedNewLimit()
    {
        var card = Card();
        Card();
        var result = (SrsReviewDto)await Service.Grade(owner, new(Guid.NewGuid(), card.Id, card.Version, null, "Good"), default);
        Assert.True(result.WasNew);
    }

    [Fact]
    public async Task OldReviewRetryDoesNotCreateAnotherActivity()
    {
        var card = Card();
        var review = new SrsReview
        {
            Id = Guid.NewGuid(),
            OwnerId = owner,
            CardId = card.Id,
            Grade = "Good",
            ReviewedAt = DateTimeOffset.UtcNow.AddDays(-90),
            DueAt = DateTimeOffset.UtcNow.AddDays(-89)
        };
        db.Add(review);
        await db.SaveChangesAsync();
        var retry = (SrsReviewDto)await Service.Grade(owner, new(review.Id, card.Id, card.Version, null, "Good"), default);
        Assert.Equal(review.Id, retry.Id);
        Assert.Single(await db.Set<SrsReview>().ToListAsync());
        Assert.Empty(await db.Set<StudyActivity>().ToListAsync());
    }

    [Fact]
    public async Task CompletedQuizRemainsAccessibleAfterFortyDays()
    {
        var session = new QuizSession
        {
            OwnerId = owner,
            Status = "Completed",
            CreatedAt = DateTimeOffset.UtcNow.AddDays(-90),
            QuestionsJson = "[]"
        };
        db.Add(session);
        await db.SaveChangesAsync();
        Assert.Equal(session.Id, Json(await Service.GetQuiz(owner, session.Id, default)).GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task StaleCardContentCannotBeGraded()
    {
        var card = Card();
        await Assert.ThrowsAsync<LearningConflictException>(() => Service.Grade(owner, new(Guid.NewGuid(), card.Id, Guid.NewGuid(), null, "Good"), default));
        Assert.Empty(await db.Set<SrsReview>().ToListAsync());
    }

    [Fact]
    public async Task QuizIncludesUnclassifiedVocabularyOnlyWhenNoLevelFilter()
    {
        for (var i = 0; i < 8; i++)
            db.Add(new Vocabulary { Word = "unclassified" + i, Reading = "reading" + i, Meaning = "meaning" + i, JlptLevel = null, JmdictEntryId = 200000 + i });
        await db.SaveChangesAsync();
        var filtered = Json(await Service.StartQuiz(owner, new(Level: 5, Count: 5), default));
        Assert.Equal(0, filtered.GetProperty("available").GetInt32());
        var all = Json(await Service.StartQuiz(owner, new(Level: 0, Count: 5), default));
        Assert.Equal(5, all.GetProperty("questions").GetArrayLength());
        Assert.Equal(0, all.GetProperty("level").GetInt32());
        Assert.All(await db.Vocabularies.ToListAsync(), v => Assert.Null(v.JlptLevel));
    }

    private sealed class FrozenClock : TimeProvider
    {
        public DateTimeOffset Now = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
