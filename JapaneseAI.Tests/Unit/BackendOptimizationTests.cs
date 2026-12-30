using System.Text.Json;
using JapaneseAI.BLL.DTOs.Dokkai;
using JapaneseAI.BLL.DTOs.Learning;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.BLL.Services;
using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.Tests.Unit;

[Trait("Category", "Unit")]
public sealed class BackendOptimizationTests
{
    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Current { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Current;
    }

    private sealed class NoopLlm : IDokkaiLlm
    {
        public Task<LlmDokkaiResult> Generate(string model, LlmDokkaiRequest request, CancellationToken ct) =>
            throw new NotSupportedException();
    }

    private sealed class SpyDokkaiRepository : IDokkaiRepository
    {
        public int LockedCalls { get; private set; }
        public int SingleArticleCalls { get; private set; }
        public int BatchArticleCalls { get; private set; }
        public DokkaiSettings? StoredSettings { get; set; } = new();
        public List<DokkaiJob> StoredJobs { get; } = [];
        public List<DokkaiArticle> StoredArticles { get; } = [];
        public List<DokkaiAttempt> StoredAttempts { get; } = [];

        public Task<T> Locked<T>(Func<Task<T>> action, CancellationToken ct)
        {
            LockedCalls++;
            return action();
        }

        public Task<DokkaiSettings> Settings(CancellationToken ct)
        {
            StoredSettings ??= new();
            return Task.FromResult(StoredSettings);
        }

        public Task<DokkaiSettings?> SettingsReadOnly(CancellationToken ct) => Task.FromResult(StoredSettings);
        public Task<List<DokkaiJob>> Jobs(Guid? owner, CancellationToken ct) =>
            Task.FromResult(StoredJobs.Where(x => owner == null || x.OwnerId == owner).ToList());
        public Task<List<DokkaiArticle>> Articles(Guid? owner, CancellationToken ct) => Task.FromResult(StoredArticles.ToList());
        public Task<List<DokkaiArticle>> ArticlesByIds(IEnumerable<Guid> ids, CancellationToken ct)
        {
            BatchArticleCalls++;
            var set = ids.ToHashSet();
            return Task.FromResult(StoredArticles.Where(x => set.Contains(x.Id)).ToList());
        }

        public Task<List<DokkaiAttempt>> Attempts(Guid owner, CancellationToken ct) =>
            Task.FromResult(StoredAttempts.Where(x => x.OwnerId == owner).ToList());
        public Task<DokkaiArticle?> Article(Guid id, CancellationToken ct)
        {
            SingleArticleCalls++;
            return Task.FromResult(StoredArticles.SingleOrDefault(x => x.Id == id));
        }

        public Task<DokkaiAttempt?> Attempt(Guid owner, Guid id, CancellationToken ct) =>
            Task.FromResult(StoredAttempts.SingleOrDefault(x => x.OwnerId == owner && x.Id == id));
        public Task<List<DokkaiReport>> Reports(CancellationToken ct) => Task.FromResult(new List<DokkaiReport>());
        public Task<List<DokkaiUsage>> Usage(CancellationToken ct) => Task.FromResult(new List<DokkaiUsage>());
        public Task<string[]> References(int level, string topic, CancellationToken ct) => Task.FromResult(Array.Empty<string>());
        public void Add<T>(T entity) where T : class { }
        public Task<bool> LeaseActive(Guid id, Guid token, CancellationToken ct) => Task.FromResult(true);
        public Task Save(CancellationToken ct) => Task.CompletedTask;
    }

    private sealed class SpyDictionaryRepository(IStudyDictionaryRepository inner) : IStudyDictionaryRepository
    {
        public int FullScanCalls { get; private set; }
        public int SingleCalls { get; private set; }
        public int BatchCalls { get; private set; }

        public Task<List<LearningCandidate>> CandidatesAsync(string subject, int? level, int limit, CancellationToken ct)
        {
            FullScanCalls++;
            return inner.CandidatesAsync(subject, level, limit, ct);
        }

        public Task<LearningCandidate?> CandidateAsync(string kind, string sourceId, CancellationToken ct)
        {
            SingleCalls++;
            return inner.CandidateAsync(kind, sourceId, ct);
        }

        public Task<List<LearningCandidate>> CandidatesByIdsAsync(string kind, IEnumerable<string> sourceIds, CancellationToken ct)
        {
            BatchCalls++;
            return inner.CandidatesByIdsAsync(kind, sourceIds, ct);
        }
    }

    private sealed class SpyAdminUserRepository(List<ApplicationUser> users, Dictionary<Guid, IList<string>> roles) : IAdminUserRepository
    {
        public int PerUserRoleCalls { get; private set; }
        public int BatchRoleCalls { get; private set; }

        public Task<AdminUserPage> ListAsync(string query, bool? disabled, int page, int pageSize, CancellationToken ct) =>
            Task.FromResult(new AdminUserPage(users, users.Count));
        public Task<AdminTotals> TotalsAsync(CancellationToken ct) => Task.FromResult(new AdminTotals(users.Count, 0, users.Count, 1));
        public Task<ApplicationUser?> FindAsync(Guid id, CancellationToken ct) => Task.FromResult(users.SingleOrDefault(x => x.Id == id));
        public Task<IList<string>> RolesAsync(ApplicationUser user)
        {
            PerUserRoleCalls++;
            return Task.FromResult(roles.GetValueOrDefault(user.Id) ?? (IList<string>)[]);
        }

        public Task<Dictionary<Guid, IList<string>>> RolesByUsersAsync(IEnumerable<Guid> userIds, CancellationToken ct)
        {
            BatchRoleCalls++;
            return Task.FromResult(roles);
        }

        public Task<bool> SaveAsync(ApplicationUser user) => Task.FromResult(true);
        public Task<string> BootstrapAsync(string email, string name, string password, CancellationToken ct) => Task.FromResult("exists");
    }

    private sealed class SpyPracticeHistoryRepository : IPracticeHistoryRepository
    {
        public int DokkaiCalls { get; private set; }
        public int ArticleCalls { get; private set; }
        public int QuizCalls { get; private set; }

        public Task<List<DokkaiAttempt>> Dokkai(Guid owner, CancellationToken ct)
        {
            DokkaiCalls++;
            return Task.FromResult(new List<DokkaiAttempt>());
        }

        public Task<List<DokkaiArticle>> Articles(Guid owner, CancellationToken ct)
        {
            ArticleCalls++;
            return Task.FromResult(new List<DokkaiArticle>());
        }

        public Task<List<QuizSession>> Quizzes(Guid owner, CancellationToken ct)
        {
            QuizCalls++;
            return Task.FromResult(new List<QuizSession>());
        }
    }

    [Fact]
    public async Task DokkaiQuotaUsesReadOnlyFastPathUnlessExpiredOrMissingSettings()
    {
        var now = DateTimeOffset.UtcNow;
        var owner = Guid.NewGuid();
        var repo = new SpyDokkaiRepository();
        var service = new DokkaiService(repo, new NoopLlm(), new FixedClock(now));

        var first = await service.Quota(owner, false, default);
        Assert.Equal(0, repo.LockedCalls);
        Assert.Equal(repo.StoredSettings!.DailyLimit, first.Limit);

        repo.StoredJobs.Add(new DokkaiJob
        {
            OwnerId = owner,
            Status = "Queued",
            QuotaDate = DokkaiPolicy.Day(now),
            CreatedAt = now.AddMinutes(-20),
            ExpiresAt = now.AddMinutes(-1)
        });
        var afterExpiry = await service.Quota(owner, false, default);
        Assert.Equal(1, repo.LockedCalls);
        Assert.Equal(0, afterExpiry.Reserved);
        Assert.Equal("Failed", repo.StoredJobs[0].Status);
    }

    [Fact]
    public async Task DokkaiHistoryBatchLoadsArticlesWithoutNPlusOne()
    {
        var owner = Guid.NewGuid();
        var repo = new SpyDokkaiRepository();
        var content = JsonSerializer.Serialize(new DokkaiContent("Title", ["passage"], [new("Q", ["a", "b", "c", "d"], 0, "v", "e", "p")]), new JsonSerializerOptions(JsonSerializerDefaults.Web));
        for (var i = 0; i < 5; i++)
        {
            var article = new DokkaiArticle { OwnerId = owner, Title = "Article " + i, Level = 5, Kind = "short", Topic = "Daily", ContentJson = content };
            repo.StoredArticles.Add(article);
            repo.StoredAttempts.Add(new DokkaiAttempt { OwnerId = owner, ArticleId = article.Id, AnswersJson = "[0]" });
        }

        var service = new DokkaiService(repo, new NoopLlm(), new FixedClock(DateTimeOffset.UtcNow));
        var history = await service.History(owner, default);
        Assert.Equal(5, history.Length);
        Assert.Equal(1, repo.BatchArticleCalls);
        Assert.Equal(0, repo.SingleArticleCalls);
    }

    [Fact]
    public async Task QuizNotebookSourceUsesBatchLookupAndSkipsDictionaryScanAndActiveQuizReturnsEarly()
    {
        await using var db = new JapaneseAIDbContext(new DbContextOptionsBuilder<JapaneseAIDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var owner = Guid.NewGuid();
        for (var i = 0; i < 8; i++)
        {
            var v = new Vocabulary { Word = "語" + i, Reading = "ご" + i, Meaning = "meaning" + i, JlptLevel = 5, JmdictEntryId = 700000 + i };
            db.Add(v);
            await db.SaveChangesAsync();
            db.Add(new NotebookEntry
            {
                OwnerId = owner,
                Key = "vocabulary:" + v.Id,
                Kind = "vocabulary",
                SourceId = v.Id.ToString(),
                Word = v.Word,
                Reading = v.Reading,
                English = v.Meaning,
                Status = "Learning"
            });
        }
        await db.SaveChangesAsync();

        var spyDict = new SpyDictionaryRepository(new StudyDictionaryRepository(db));
        var quiz = new QuizService(
            new QuizRepository(db),
            new StudyUnitOfWork(db),
            new LearningSettingsRepository(db),
            new StudyActivityRepository(db),
            new FixedClock(DateTimeOffset.UtcNow),
            spyDict,
            new NotebookRepository(db));

        var started = await quiz.StartQuiz(owner, new(Subject: "vocabulary", Mode: "meaning", Level: 5, Source: "notebook", Language: "en", Count: 5), default);
        var session = Assert.IsType<QuizSessionDto>(started);
        Assert.Equal(5, session.Questions.Count());
        Assert.Equal(0, spyDict.FullScanCalls);
        Assert.Equal(0, spyDict.SingleCalls);
        Assert.Equal(1, spyDict.BatchCalls);

        // Starting again without AbandonActive should return active session immediately without hitting dictionary
        var resumed = await quiz.StartQuiz(owner, new(Subject: "vocabulary", Mode: "meaning", Level: 5, Source: "dictionary", Language: "en", Count: 5), default);
        var resumedSession = Assert.IsType<QuizSessionDto>(resumed);
        Assert.Equal(session.Id, resumedSession.Id);
        Assert.Equal(0, spyDict.FullScanCalls);
        Assert.Equal(1, spyDict.BatchCalls);
    }

    [Fact]
    public async Task AdminUserListLoadsRolesInSingleBatch()
    {
        var u1 = new ApplicationUser { Id = Guid.NewGuid(), Email = "a@example.test", DisplayName = "A" };
        var u2 = new ApplicationUser { Id = Guid.NewGuid(), Email = "b@example.test", DisplayName = "B" };
        var repo = new SpyAdminUserRepository([u1, u2], new Dictionary<Guid, IList<string>> { [u1.Id] = ["User"], [u2.Id] = ["User", "Admin"] });
        var service = new AdminUserService(repo);
        var page = await service.ListAsync(null, null, 1, 20, default);
        Assert.Equal(2, page.Items.Count);
        Assert.Equal(1, repo.BatchRoleCalls);
        Assert.Equal(0, repo.PerUserRoleCalls);
        Assert.Contains("Admin", page.Items.Single(x => x.Id == u2.Id).Roles);
    }

    [Fact]
    public async Task PracticeHistorySkipsUnrequestedPracticeKindQueries()
    {
        var owner = Guid.NewGuid();
        var repo = new SpyPracticeHistoryRepository();
        var service = new PracticeHistoryService(repo);

        await service.Get(owner, "quiz", "all", 1, 10, default);
        Assert.Equal(0, repo.DokkaiCalls);
        Assert.Equal(0, repo.ArticleCalls);
        Assert.Equal(1, repo.QuizCalls);

        await service.Get(owner, "dokkai", "all", 1, 10, default);
        Assert.Equal(1, repo.DokkaiCalls);
        Assert.Equal(0, repo.ArticleCalls); // skipped because dokkai attempts is empty
        Assert.Equal(1, repo.QuizCalls);
    }
}
