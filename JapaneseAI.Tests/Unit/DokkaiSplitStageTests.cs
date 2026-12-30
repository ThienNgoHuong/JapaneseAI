using JapaneseAI.BLL.DTOs.AiUsage;
using JapaneseAI.BLL.DTOs.Dokkai;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.BLL.Services;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;

namespace JapaneseAI.Tests.Unit;

[Trait("Category", "Unit")]
public sealed class DokkaiSplitStageTests
{
    private sealed class FixedClock : TimeProvider
    {
        public DateTimeOffset Current { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Current;
    }

    private sealed class InMemoryDokkaiRepository : IDokkaiRepository
    {
        public DokkaiSettings CurrentSettings { get; } = new() { RequestsPerMinute = 100, Concurrency = 1 };
        public List<DokkaiJob> StoredJobs { get; } = [];
        public List<DokkaiArticle> StoredArticles { get; } = [];
        public List<DokkaiUsage> StoredUsage { get; } = [];

        public Task<T> Locked<T>(Func<Task<T>> action, CancellationToken ct) => action();
        public Task<DokkaiSettings> Settings(CancellationToken ct) => Task.FromResult(CurrentSettings);
        public Task<DokkaiSettings?> SettingsReadOnly(CancellationToken ct) => Task.FromResult<DokkaiSettings?>(CurrentSettings);
        public Task<List<DokkaiJob>> Jobs(Guid? owner, CancellationToken ct) => Task.FromResult(StoredJobs.Where(x => owner == null || x.OwnerId == owner).ToList());
        public Task<List<DokkaiArticle>> Articles(Guid? owner, CancellationToken ct) => Task.FromResult(StoredArticles.ToList());
        public Task<List<DokkaiArticle>> ArticlesByIds(IEnumerable<Guid> ids, CancellationToken ct) => Task.FromResult(StoredArticles.Where(x => ids.Contains(x.Id)).ToList());
        public Task<List<DokkaiAttempt>> Attempts(Guid owner, CancellationToken ct) => Task.FromResult(new List<DokkaiAttempt>());
        public Task<DokkaiArticle?> Article(Guid id, CancellationToken ct) => Task.FromResult(StoredArticles.SingleOrDefault(x => x.Id == id));
        public Task<DokkaiAttempt?> Attempt(Guid owner, Guid id, CancellationToken ct) => Task.FromResult<DokkaiAttempt?>(null);
        public Task<List<DokkaiReport>> Reports(CancellationToken ct) => Task.FromResult(new List<DokkaiReport>());
        public Task<List<DokkaiUsage>> Usage(CancellationToken ct) => Task.FromResult(StoredUsage);
        public Task<string[]> References(int level, string topic, CancellationToken ct) => Task.FromResult(new[] { $"N{level} word: 概念" });
        public void Add<T>(T entity) where T : class
        {
            if (entity is DokkaiJob j) StoredJobs.Add(j);
            else if (entity is DokkaiArticle a) StoredArticles.Add(a);
            else if (entity is DokkaiUsage u) StoredUsage.Add(u);
        }

        public Task<bool> LeaseActive(Guid id, Guid token, CancellationToken ct) => Task.FromResult(true);
        public Task Save(CancellationToken ct) => Task.CompletedTask;
    }

    private sealed class CapturingUsage : IAiUsageService
    {
        public List<AiCallRecord> Records { get; } = [];
        public Task Record(AiCallRecord record, CancellationToken ct = default)
        {
            Records.Add(record);
            return Task.CompletedTask;
        }

        public Task<AiUsageDashboard> Query(AiUsageQuery query, CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class SplitLlmStub : ISplitStageDokkaiLlm
    {
        public int SingleStageCalls { get; private set; }
        public int PassageCalls { get; private set; }
        public int RepairCalls { get; private set; }
        public int QuestionCalls { get; private set; }
        public LlmPassageRepairRequest? LastRepairRequest { get; private set; }
        public LlmQuestionsRequest? LastQuestionRequest { get; private set; }

        public bool FailFirstPassageLength { get; set; }
        public bool FailFirstQuestionEvidence { get; set; }

        private static string ValidLongText() => string.Join("\n\n", Enumerable.Repeat(new string('日', 200), 5));

        public Task<LlmDokkaiResult> Generate(string model, LlmDokkaiRequest request, CancellationToken ct)
        {
            SingleStageCalls++;
            return Task.FromResult(new LlmDokkaiResult(DokkaiQualityTests.Content(request.Level, request.Kind, request.Length), 10, 20, null));
        }

        public Task<LlmPassageResult> GeneratePassages(string model, LlmDokkaiRequest request, CancellationToken ct)
        {
            PassageCalls++;
            var text = FailFirstPassageLength && PassageCalls == 1
                ? string.Join("\n\n", Enumerable.Repeat(new string('日', 100), 4)) // 400 chars < 750 min for N1 long
                : ValidLongText();
            return Task.FromResult(new LlmPassageResult(new DokkaiPassageDraft("N1 長文", [text]), 100, 300, 10));
        }

        public Task<LlmPassageResult> RepairPassages(string model, LlmPassageRepairRequest request, CancellationToken ct)
        {
            RepairCalls++;
            LastRepairRequest = request;
            return Task.FromResult(new LlmPassageResult(new DokkaiPassageDraft("N1 長文 (修正)", [ValidLongText()]), 120, 350, 15));
        }

        public Task<LlmQuestionsResult> GenerateQuestions(string model, LlmQuestionsRequest request, CancellationToken ct)
        {
            QuestionCalls++;
            LastQuestionRequest = request;
            var questions = Enumerable.Range(0, request.Questions).Select(i =>
                new DokkaiQuestion(
                    "Question " + (i + 1),
                    ["A", "B", "C", "D"],
                    i % 4,
                    "Giải thích",
                    "Explanation",
                    FailFirstQuestionEvidence && QuestionCalls == 1 && i == 1 ? "存在しない引用テキスト" : "日日日")).ToArray();
            return Task.FromResult(new LlmQuestionsResult(questions, 200, 400, 20));
        }
    }

    [Fact]
    public async Task Stage1LengthErrorTriggersInPlaceRepairAndThenStage2()
    {
        var repo = new InMemoryDokkaiRepository();
        var llm = new SplitLlmStub { FailFirstPassageLength = true };
        var usage = new CapturingUsage();
        var clock = new FixedClock();
        var owner = Guid.NewGuid();
        var service = new DokkaiService(repo, llm, clock, usage);

        await service.Generate(owner, false, new(Guid.NewGuid(), 1, "long", "Culture"), default);
        await service.Process(default);

        Assert.Equal(0, llm.SingleStageCalls);
        Assert.Equal(1, llm.PassageCalls);
        Assert.Equal(1, llm.RepairCalls);
        Assert.Equal(1, llm.QuestionCalls);
        Assert.NotNull(llm.LastRepairRequest);
        Assert.Contains("Expand by approximately", llm.LastRepairRequest!.ValidationFeedback);
        Assert.Equal("Succeeded", repo.StoredJobs.Single().Status);
        var article = Assert.Single(repo.StoredArticles);
        Assert.Equal("dokkai-v5", article.PromptVersion);
        Assert.Equal(3, usage.Records.Count); // Stage 1 failed + Stage 1b succeeded + Stage 2 succeeded
        Assert.Equal("LengthRejected", usage.Records[0].ErrorCode);
        Assert.Equal("Succeeded", usage.Records[1].Status);
        Assert.Equal("Succeeded", usage.Records[2].Status);
    }

    [Fact]
    public async Task Stage2EvidenceErrorRetriesOnlyQuestionsPreservingStage1Passages()
    {
        var repo = new InMemoryDokkaiRepository();
        var llm = new SplitLlmStub { FailFirstQuestionEvidence = true };
        var usage = new CapturingUsage();
        var clock = new FixedClock();
        var owner = Guid.NewGuid();
        var service = new DokkaiService(repo, llm, clock, usage);

        await service.Generate(owner, false, new(Guid.NewGuid(), 1, "long", "Culture"), default);
        await service.Process(default);

        Assert.Equal(1, llm.PassageCalls);
        Assert.Equal(0, llm.RepairCalls);
        Assert.Equal(2, llm.QuestionCalls);
        Assert.NotNull(llm.LastQuestionRequest?.ValidationFeedback);
        Assert.Contains("Question 2", llm.LastQuestionRequest!.ValidationFeedback);
        Assert.Equal("Succeeded", repo.StoredJobs.Single().Status);
        Assert.Single(repo.StoredArticles);
        Assert.Equal(3, usage.Records.Count);
    }

    [Fact]
    public async Task ShortReadingUsesSingleStageWithoutCallingSplitMethods()
    {
        var repo = new InMemoryDokkaiRepository();
        var llm = new SplitLlmStub();
        var clock = new FixedClock();
        var service = new DokkaiService(repo, llm, clock);

        await service.Generate(Guid.NewGuid(), false, new(Guid.NewGuid(), 5, "short", "Daily life"), default);
        await service.Process(default);

        Assert.Equal(1, llm.SingleStageCalls);
        Assert.Equal(0, llm.PassageCalls);
        Assert.Equal(0, llm.QuestionCalls);
        Assert.Equal("Succeeded", repo.StoredJobs.Single().Status);
    }
}
