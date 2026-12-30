using System.Text.Json;
using JapaneseAI.BLL.DTOs.AiUsage;
using JapaneseAI.BLL.DTOs.Dokkai;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;

namespace JapaneseAI.BLL.Services;
public sealed class DokkaiService : IDokkaiService
{
    private readonly IAiUsageService? _usage;
    private readonly IDokkaiRepository _repository;
    private readonly IDokkaiLlm _llm;
    private readonly TimeProvider _clock;
    public DokkaiService(
        IDokkaiRepository repository,
        IDokkaiLlm llm,
        TimeProvider clock,
        IAiUsageService? usage = null)
    {
        _repository = repository;
        _llm = llm;
        _clock = clock;
        _usage = usage;
    }

    private DateTimeOffset Now => _clock.GetUtcNow();

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static bool Active(DokkaiJob j) => j.Status is "Queued" or "Running" or "Waiting";
    private static DokkaiJobView View(DokkaiJob j) => new(j.Id, j.Level, j.Kind, j.Topic, j.Status, j.Calls, "", j.ArticleId, j.CreatedAt);
    private static DokkaiConfig View(DokkaiSettings s) =>
        new(s.Enabled, s.Paused, s.Model, s.DailyLimit, s.Concurrency, s.RequestsPerMinute, s.Capacity, s.TimeoutSeconds, DokkaiPolicy.RetryLimit(s.Retries), s.LifetimeMinutes, s.Version);
    private static (int? CharacterCount, int QuestionCount) InspectStats(DokkaiArticle a)
    {
        try
        {
            var content = JsonSerializer.Deserialize<DokkaiContent>(a.ContentJson, Json);
            var actual = content?.Passages is not null ? content.Passages.Sum(DokkaiPolicy.CharacterCount) : (int?)null;
            return (actual, content?.Questions?.Length ?? 0);
        }
        catch (JsonException)
        {
            return (null, 0);
        }
    }

    private static DokkaiArticleView ViewArticle(DokkaiArticle a, int? actual) =>
        new(a.Id, a.Level, a.Kind, a.Topic, a.Title, a.Hidden, a.CreatedAt, CharacterCount: actual, TargetLength: DokkaiPolicy.Length(a.Level, a.Kind));

    private static DokkaiArticleView View(DokkaiArticle a) => ViewArticle(a, InspectStats(a).CharacterCount);

    public async Task<DokkaiQuota> Quota(Guid o, bool admin, CancellationToken ct)
    {
        var settings = await _repository.SettingsReadOnly(ct);
        var jobs = await _repository.Jobs(o, ct);
        if (settings is null || jobs.Any(x => Active(x) && x.ExpiresAt <= Now))
        {
            return await _repository.Locked(async () =>
            {
                var s = await _repository.Settings(ct);
                var lockedJobs = await _repository.Jobs(o, ct);
                foreach (var expired in lockedJobs.Where(x => Active(x) && x.ExpiresAt <= Now))
                {
                    expired.Status = "Failed";
                    expired.Error = "Generation expired. Quota released.";
                }

                var lockedDay = DokkaiPolicy.Day(Now);
                return new DokkaiQuota(s.DailyLimit, lockedJobs.Count(x => x.QuotaDate == lockedDay && x.Status == "Succeeded"), lockedJobs.Count(x => x.QuotaDate == lockedDay && Active(x)), new DateTimeOffset(lockedDay.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(7)), admin);
            }, ct);
        }

        var day = DokkaiPolicy.Day(Now);
        return new DokkaiQuota(settings.DailyLimit, jobs.Count(x => x.QuotaDate == day && x.Status == "Succeeded"), jobs.Count(x => x.QuotaDate == day && Active(x)), new DateTimeOffset(day.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(7)), admin);
    }
    public Task<DokkaiJobView> Generate(Guid o, bool admin, GenerateDokkai i, CancellationToken ct)
    {
        DokkaiPolicy.Count(i.Level, i.Kind);
        if (i.OperationId == Guid.Empty || i.Topic is null || i.Topic.Length > 200)
            throw new ArgumentException("Enter a topic (1–200 characters) and operation ID.");
        return _repository.Locked(async () =>
        {
            var s = await _repository.Settings(ct);
            var jobs = await _repository.Jobs(null, ct);
            foreach (var expired in jobs.Where(x => Active(x) && x.ExpiresAt <= Now))
            {
                expired.Status = "Failed";
                expired.Error = "Generation expired. Quota released.";
            }

            var prior = jobs.FirstOrDefault(x => x.OwnerId == o && x.OperationId == i.OperationId);
            if (prior != null)
            {
                if (prior.Level != i.Level || prior.Kind != i.Kind || (!string.IsNullOrWhiteSpace(i.Topic) && prior.Topic != i.Topic.Trim()))
                    throw new LearningConflictException("Request ID already used.");
                return View(prior);
            }

            if (!s.Enabled)
                throw new LearningConflictException("Generation is temporarily disabled.");
            if (!admin && jobs.Any(x => x.OwnerId == o && Active(x)))
                throw new LearningConflictException("You already have an active generation.");
            if (jobs.Count(Active) >= s.Capacity)
                throw new LearningConflictException("The generation queue is full. Try later.");
            var day = DokkaiPolicy.Day(Now);
            if (!admin && jobs.Count(x => x.OwnerId == o && x.QuotaDate == day && (Active(x) || x.Status == "Succeeded")) >= s.DailyLimit)
                throw new LearningConflictException("Daily generation limit reached.");
            var j = new DokkaiJob
            {
                OwnerId = o,
                OperationId = i.OperationId,
                Level = i.Level,
                Kind = i.Kind,
                Topic = string.IsNullOrWhiteSpace(i.Topic) ? DokkaiPolicy.RandomTopic() : i.Topic.Trim(),
                Exempt = admin,
                QuotaDate = day,
                CreatedAt = Now,
                ExpiresAt = Now.AddMinutes(s.LifetimeMinutes),
                NextAt = Now
            };
            _repository.Add(j);
            return View(j);
        }, ct);
    }

    public async Task<DokkaiJobView[]> Jobs(Guid? o, CancellationToken ct) =>
        (await _repository.Jobs(o, ct)).Take(100).Select(j => View(j) with { Error = o == null ? j.Error : "" }).ToArray();
    public async Task<DokkaiArticleView[]> Library(Guid? o, CancellationToken ct)
    {
        var articles = await _repository.Articles(o, ct);
        if (o == null)
            return articles.Select(View).ToArray();
        var attempts = await _repository.Attempts(o.Value, ct);
        var attemptsByArticle = attempts.GroupBy(x => x.ArticleId).ToDictionary(g => g.Key, g => g.ToArray());
        return articles.Select(a =>
        {
            var mine = attemptsByArticle.GetValueOrDefault(a.Id) ?? [];
            var active = mine.FirstOrDefault(x => x.SubmittedAt == null);
            var completed = mine.Where(x => x.SubmittedAt != null).OrderByDescending(x => x.SubmittedAt).ToArray();
            var (actual, count) = InspectStats(a);
            return ViewArticle(a, actual) with
            {
                Status = active != null ? "InProgress" : completed.Length > 0 ? "Completed" : "New",
                ActiveAttemptId = active?.Id,
                Answered = active == null ? 0 : JsonSerializer.Deserialize<int?[]>(active.AnswersJson)!.Count(x => x.HasValue),
                Total = count,
                LatestScore = completed.FirstOrDefault()?.Score,
                CompletedCount = completed.Length,
                LatestAttemptId = completed.FirstOrDefault()?.Id
            };
        }).ToArray();
    }

    private DokkaiAttemptView AttemptView(DokkaiAttempt a, DokkaiArticle article)
    {
        var c = JsonSerializer.Deserialize<DokkaiContent>(article.ContentJson, Json)!;
        var done = a.SubmittedAt != null;
        return new(a.Id, article.Id, article.Title, c.Passages, c.Questions.Select(q => new DokkaiAnswerView(q.Prompt, q.Options, done ? q.Correct : null, done ? q.ExplanationVi : null, done ? q.ExplanationEn : null, done ? q.Evidence : null)).ToArray(), JsonSerializer.Deserialize<int?[]>(a.AnswersJson)!, done, done ? a.Score : null, a.Version);
    }

    public Task<DokkaiAttemptView> Start(Guid o, Guid? id, int? level, string? kind, string? topic, CancellationToken ct) => _repository.Locked(async () =>
    {
        var attempts = await _repository.Attempts(o, ct);
        DokkaiArticle? a;
        if (id.HasValue)
        {
            a = await _repository.Article(id.Value, ct);
            if (a == null || (a.OwnerId != o && !attempts.Any(x => x.ArticleId == id)))
                throw new LearningMissingException();
        }
        else
        {
            var all = (await _repository.Articles(null, ct)).Where(x => !x.Hidden && (!level.HasValue || x.Level == level) && (string.IsNullOrEmpty(kind) || x.Kind == kind) && (string.IsNullOrWhiteSpace(topic) || (DokkaiPolicy.TopicGroup(topic) == "Other" ? x.Topic.Contains(topic, StringComparison.OrdinalIgnoreCase) : DokkaiPolicy.TopicGroup(x.Topic) == DokkaiPolicy.TopicGroup(topic)))).ToArray();
            var fresh = all.Where(x => attempts.All(t => t.ArticleId != x.Id)).ToArray();
            if (fresh.Length == 0)
                throw new LearningConflictException("No unattempted matching article. Change filters or reopen a previous article.");
            var groups = fresh.GroupBy(x => DokkaiPolicy.TopicGroup(x.Topic)).ToArray();
            var pool = groups[Random.Shared.Next(groups.Length)].ToArray();
            a = pool[Random.Shared.Next(pool.Length)];
        }

        var active = attempts.FirstOrDefault(x => x.ArticleId == a.Id && x.SubmittedAt == null);
        if (active != null)
            return AttemptView(active, a);
        var count = JsonSerializer.Deserialize<DokkaiContent>(a.ContentJson, Json)!.Questions.Length;
        var item = new DokkaiAttempt
        {
            OwnerId = o,
            ArticleId = a.Id,
            CreatedAt = Now,
            AnswersJson = JsonSerializer.Serialize(new int?[count])
        };
        _repository.Add(item);
        return AttemptView(item, a);
    }, ct);
    public async Task<DokkaiAttemptView> Get(Guid o, Guid id, CancellationToken ct)
    {
        var a = await _repository.Attempt(o, id, ct) ?? throw new LearningMissingException();
        return AttemptView(a, (await _repository.Article(a.ArticleId, ct))!);
    }

    public async Task<DokkaiAttemptView[]> History(Guid o, CancellationToken ct)
    {
        var items = (await _repository.Attempts(o, ct)).Take(100).ToList();
        if (items.Count == 0)
            return [];
        var articles = (await _repository.ArticlesByIds(items.Select(x => x.ArticleId), ct)).ToDictionary(x => x.Id);
        var result = new List<DokkaiAttemptView>(items.Count);
        foreach (var a in items)
        {
            if (articles.TryGetValue(a.ArticleId, out var article))
                result.Add(AttemptView(a, article));
        }

        return result.ToArray();
    }

    public Task<DokkaiAttemptView> Answer(Guid o, Guid id, DokkaiAnswerInput i, CancellationToken ct) => _repository.Locked(async () =>
    {
        var a = await _repository.Attempt(o, id, ct) ?? throw new LearningMissingException();
        var article = (await _repository.Article(a.ArticleId, ct))!;
        if (a.SubmittedAt != null)
            return AttemptView(a, article);
        if (a.Version != i.Version)
            throw new LearningConflictException("Attempt changed. Reload before saving.");
        var c = JsonSerializer.Deserialize<DokkaiContent>(article.ContentJson, Json)!;
        if (i.Answers == null || i.Answers.Length != c.Questions.Length || i.Answers.Any(x => x.HasValue && (x < 0 || x > 3)) || (i.Submit && i.Answers.Any(x => !x.HasValue)))
            throw new ArgumentException("Answer every question before submitting.");
        a.AnswersJson = JsonSerializer.Serialize(i.Answers);
        a.Version = Guid.NewGuid();
        if (i.Submit)
        {
            a.SubmittedAt = Now;
            a.Score = c.Questions.Where((q, n) => i.Answers[n] == q.Correct).Count();
        }

        return AttemptView(a, article);
    }, ct);
    public Task<bool> Report(Guid o, Guid id, DokkaiReportInput i, CancellationToken ct) => _repository.Locked(async () =>
    {
        var a = await _repository.Article(id, ct) ?? throw new LearningMissingException();
        if (a.OwnerId != o && !(await _repository.Attempts(o, ct)).Any(x => x.ArticleId == id))
            throw new LearningMissingException();
        if (i.Reason is not ("content" or "answer" or "ambiguous" or "level" or "inappropriate" or "other") || i.Description == null || i.Description.Length > 2000)
            throw new ArgumentException("Invalid report.");
        var count = JsonSerializer.Deserialize<DokkaiContent>(a.ContentJson, Json)!.Questions.Length;
        if (i.Question.HasValue && (i.Question < 0 || i.Question >= count))
            throw new ArgumentException("Invalid question.");
        if ((await _repository.Reports(ct)).Any(x => x.OwnerId == o && x.ArticleId == id && x.Question == i.Question && x.Status == "Open"))
            return true;
        _repository.Add(new DokkaiReport { OwnerId = o, ArticleId = id, Question = i.Question, Reason = i.Reason, Description = i.Description, CreatedAt = Now });
        return true;
    }, ct);
    public async Task<DokkaiReportView[]> Reports(CancellationToken ct) =>
        (await _repository.Reports(ct)).Select(x => new DokkaiReportView(x.Id, x.ArticleId, x.Question, x.Reason, x.Description, x.Status, x.CreatedAt)).ToArray();
    public Task<bool> Resolve(Guid id, string status, CancellationToken ct) => _repository.Locked(async () =>
    {
        if (status is not ("Open" or "Reviewing" or "Resolved" or "Dismissed"))
            throw new ArgumentException("Invalid status.");
        var r = (await _repository.Reports(ct)).SingleOrDefault(x => x.Id == id) ?? throw new LearningMissingException();
        r.Status = status;
        return true;
    }, ct);
    public async Task<DokkaiContent> Inspect(Guid id, CancellationToken ct)
    {
        var a = await _repository.Article(id, ct) ?? throw new LearningMissingException();
        return JsonSerializer.Deserialize<DokkaiContent>(a.ContentJson, Json)!;
    }

    public Task<Guid> Edit(Guid owner, Guid id, DokkaiContent input, CancellationToken ct) => _repository.Locked(async () =>
    {
        var a = await _repository.Article(id, ct) ?? throw new LearningMissingException();
        var content = DokkaiPolicy.Validate(input, a.Level, a.Kind);
        var next = new DokkaiArticle
        {
            OwnerId = owner,
            Level = a.Level,
            Kind = a.Kind,
            Topic = a.Topic,
            Title = content.Title!,
            ContentJson = JsonSerializer.Serialize(content, Json),
            Model = a.Model,
            PromptVersion = a.PromptVersion + "-admin",
            CreatedAt = Now
        };
        a.Hidden = true;
        _repository.Add(next);
        return next.Id;
    }, ct);
    public async Task<DokkaiJobView> Retry(Guid owner, bool admin, Guid id, CancellationToken ct)
    {
        var prior = (await _repository.Jobs(admin ? null : owner, ct)).SingleOrDefault(x => x.Id == id) ?? throw new LearningMissingException();
        if (prior.Status != "Failed")
            throw new LearningConflictException("Only failed jobs can be retried.");
        return await Generate(prior.OwnerId, prior.Exempt, new(prior.Id, prior.Level, prior.Kind, prior.Topic), ct);
    }

    public Task<bool> Hide(Guid id, bool hidden, CancellationToken ct) => _repository.Locked(async () =>
    {
        var a = await _repository.Article(id, ct) ?? throw new LearningMissingException();
        a.Hidden = hidden;
        return true;
    }, ct);
    public Task<DokkaiConfig> Config(CancellationToken ct) => _repository.Locked(async () => View(await _repository.Settings(ct)), ct);
    public Task<DokkaiConfig> Configure(Guid o, DokkaiConfig i, CancellationToken ct) => _repository.Locked(async () =>
    {
        if (i.DailyLimit is < 1 or > 100 || i.Concurrency is < 1 or > 10 || i.RequestsPerMinute is < 1 or > 100 || i.Capacity is < 1 or > 1000 || i.TimeoutSeconds is < 10 or > 300 || i.Retries is < 0 or > 1 || i.LifetimeMinutes is < 1 or > 60 || string.IsNullOrWhiteSpace(i.Model) || i.Model.Length > 100 || !System.Text.RegularExpressions.Regex.IsMatch(i.Model, @"^gemini-[a-z0-9.\-]+$"))
            throw new ArgumentException("Invalid AI settings.");
        var s = await _repository.Settings(ct);
        if (s.Version != i.Version)
            throw new LearningConflictException("Settings changed. Reload.");
        var before = JsonSerializer.Serialize(View(s));
        s.Enabled = i.Enabled;
        s.Paused = i.Paused;
        s.Model = i.Model;
        s.DailyLimit = i.DailyLimit;
        s.Concurrency = i.Concurrency;
        s.RequestsPerMinute = i.RequestsPerMinute;
        s.Capacity = i.Capacity;
        s.TimeoutSeconds = i.TimeoutSeconds;
        s.Retries = i.Retries;
        s.LifetimeMinutes = i.LifetimeMinutes;
        s.Version = Guid.NewGuid();
        _repository.Add(new DokkaiSettingAudit { OwnerId = o, BeforeJson = before, AfterJson = JsonSerializer.Serialize(View(s)), CreatedAt = Now });
        return View(s);
    }, ct);
    public async Task<DokkaiUsageView[]> Usage(CancellationToken ct) =>
        (await _repository.Usage(ct)).Select(x => new DokkaiUsageView(x.JobId, x.Model, x.Status, x.InputTokens, x.OutputTokens, x.ThinkingTokens, x.DurationMs, x.CreatedAt)).ToArray();
    public Task<bool> Cancel(Guid o, bool admin, Guid id, CancellationToken ct) => _repository.Locked(async () =>
    {
        var j = (await _repository.Jobs(admin ? null : o, ct)).SingleOrDefault(x => x.Id == id) ?? throw new LearningMissingException();
        if (j.Status == "Cancelled")
            return true;
        if (!Active(j))
            throw new LearningConflictException("Generation already finished. Refresh to see its result.");
        j.Status = "Cancelled";
        j.LeaseToken = null;
        return true;
    }, ct);
    public async Task Process(CancellationToken ct)
    {
        var claim = await _repository.Locked(async () =>
        {
            var s = await _repository.Settings(ct);
            var jobs = await _repository.Jobs(null, ct);
            foreach (var stale in jobs.Where(x => Active(x) && (x.ExpiresAt <= Now || (x.Calls >= 1 + DokkaiPolicy.RetryLimit(s.Retries) && (x.Status != "Running" || x.LeaseUntil <= Now)))))
            {
                stale.Status = "Failed";
                stale.Error = "Generation expired. Quota released.";
            }

            if (s.Paused)
                return ((DokkaiJob Job, DokkaiSettings Settings)?)null;
            var running = jobs.Count(x => x.Status == "Running" && x.LeaseUntil > Now);
            if (running >= s.Concurrency)
                return null;
            // Starts are durably spaced under the same database lock across all instances.
            var last = jobs.Where(x => x.LastStartedAt != null).Select(x => x.LastStartedAt!.Value).DefaultIfEmpty(DateTimeOffset.MinValue).Max();
            if ((Now - last).TotalSeconds < 60.0 / s.RequestsPerMinute)
                return null;
            var j = jobs.Where(x => Active(x) && x.ExpiresAt > Now && x.NextAt <= Now && (x.Status != "Running" || x.LeaseUntil <= Now)).OrderBy(x => x.CreatedAt).FirstOrDefault();
            if (j == null)
                return null;
            j.Status = "Running";
            j.Calls++;
            j.LastStartedAt = Now;
            j.LeaseToken = Guid.NewGuid();
            j.LeaseUntil = Now.AddSeconds(s.TimeoutSeconds + 30);
            if (j.Model == "")
                j.Model = s.Model;
            return (j, s);
        }, ct);
        if (claim == null)
            return;
        var (job, settings) = claim.Value;
        var token = job.LeaseToken;
        var started = Now;
        LlmDokkaiResult? result = null;
        string? error = null;
        var retry = false;
        var delay = 30;
        AiProviderUsage? providerUsage = null;
        string? errorCode = null;
        var telemetryStatus = "Failed";
        var validated = false;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(settings.TimeoutSeconds));
        using var monitorStop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var cancelled = false;
        async Task Watch()
        {
            try
            {
                while (!monitorStop.IsCancellationRequested)
                {
                    await Task.Delay(1000, monitorStop.Token);
                    if (!await _repository.LeaseActive(job.Id, token!.Value, monitorStop.Token))
                    {
                        cancelled = true;
                        timeout.Cancel();
                        return;
                    }
                }
            }
            catch (OperationCanceledException) when (monitorStop.IsCancellationRequested)
            {
            }
        }

        var monitor = Watch();
        var useSplitStage = DokkaiPolicy.IsSplitStageKind(job.Kind) && _llm is ISplitStageDokkaiLlm;
        var stageCalls = 0;
        var recordedSplitTelemetry = false;
        int? AddTokens(int? a, int? b) => a.HasValue || b.HasValue ? (a ?? 0) + (b ?? 0) : null;
        int? totalInput = null, totalOutput = null, totalThinking = null;

        async Task RecordStageUsage(int attempt, DateTimeOffset callStart, string status, string? code, AiProviderUsage? usage, int? inTok, int? outTok, int? thinkTok)
        {
            if (_usage is null)
                return;
            recordedSplitTelemetry = true;
            await _usage.Record(new(
                Guid.NewGuid(),
                job.Id,
                job.OwnerId,
                attempt,
                "Dokkai",
                usage?.Model ?? job.Model,
                status,
                code,
                callStart,
                (long)(Now - callStart).TotalMilliseconds,
                usage ?? (inTok.HasValue || outTok.HasValue || thinkTok.HasValue ? new AiProviderUsage(Model: job.Model, InputTokens: inTok, OutputTokens: outTok, ThinkingTokens: thinkTok) : null)));
        }

        string ClassifyValidationError(string message) =>
            message.StartsWith("Passage length", StringComparison.Ordinal) ? "LengthRejected" : "ContentRejected";

        try
        {
            var references = await _repository.References(job.Level, job.Topic, timeout.Token);
            var questionCount = DokkaiPolicy.Count(job.Level, job.Kind);
            var targetLength = DokkaiPolicy.Length(job.Level, job.Kind);

            if (useSplitStage && _llm is ISplitStageDokkaiLlm split)
            {
                const int maxStageCalls = 3;
                var baseReq = new LlmDokkaiRequest(
                    job.Level,
                    job.Kind,
                    job.Topic,
                    questionCount,
                    targetLength,
                    references,
                    DokkaiPolicy.RetryValidationFeedback(job.Error, job.Level, job.Kind));

                // Stage 1: Generate Japanese passage(s) + title
                stageCalls++;
                var s1Start = Now;
                LlmPassageResult pRes;
                try
                {
                    pRes = await split.GeneratePassages(job.Model, baseReq, timeout.Token);
                    totalInput = AddTokens(totalInput, pRes.InputTokens);
                    totalOutput = AddTokens(totalOutput, pRes.OutputTokens);
                    totalThinking = AddTokens(totalThinking, pRes.ThinkingTokens);
                }
                catch (DokkaiProviderException e)
                {
                    await RecordStageUsage(stageCalls, s1Start, "Failed", "ProviderRejected", e.Usage, null, null, null);
                    throw;
                }

                string validTitle;
                string[] validPassages;
                try
                {
                    (validTitle, validPassages) = DokkaiPolicy.ValidatePassages(pRes.Draft.Title, pRes.Draft.Passages, job.Level, job.Kind);
                    await RecordStageUsage(stageCalls, s1Start, "Succeeded", null, pRes.Usage, pRes.InputTokens, pRes.OutputTokens, pRes.ThinkingTokens);
                }
                catch (ArgumentException passErr)
                {
                    await RecordStageUsage(stageCalls, s1Start, "Failed", ClassifyValidationError(passErr.Message), pRes.Usage, pRes.InputTokens, pRes.OutputTokens, pRes.ThinkingTokens);
                    if (stageCalls >= maxStageCalls || pRes.Draft.Passages is null || pRes.Draft.Passages.Length == 0 || timeout.IsCancellationRequested)
                        throw;

                    // Stage 1b: In-place passage expand/trim/paragraph repair
                    var repairFeedback = DokkaiPolicy.RetryValidationFeedback(passErr.Message, job.Level, job.Kind) ?? passErr.Message;
                    stageCalls++;
                    var s1bStart = Now;
                    LlmPassageResult repairRes;
                    try
                    {
                        repairRes = await split.RepairPassages(job.Model, new(job.Level, job.Kind, job.Topic, targetLength, pRes.Draft.Title, pRes.Draft.Passages, repairFeedback), timeout.Token);
                        totalInput = AddTokens(totalInput, repairRes.InputTokens);
                        totalOutput = AddTokens(totalOutput, repairRes.OutputTokens);
                        totalThinking = AddTokens(totalThinking, repairRes.ThinkingTokens);
                    }
                    catch (DokkaiProviderException e)
                    {
                        await RecordStageUsage(stageCalls, s1bStart, "Failed", "ProviderRejected", e.Usage, null, null, null);
                        throw;
                    }

                    try
                    {
                        (validTitle, validPassages) = DokkaiPolicy.ValidatePassages(repairRes.Draft.Title, repairRes.Draft.Passages, job.Level, job.Kind);
                        await RecordStageUsage(stageCalls, s1bStart, "Succeeded", null, repairRes.Usage, repairRes.InputTokens, repairRes.OutputTokens, repairRes.ThinkingTokens);
                    }
                    catch (ArgumentException repairErr)
                    {
                        await RecordStageUsage(stageCalls, s1bStart, "Failed", ClassifyValidationError(repairErr.Message), repairRes.Usage, repairRes.InputTokens, repairRes.OutputTokens, repairRes.ThinkingTokens);
                        throw;
                    }
                }

                timeout.Token.ThrowIfCancellationRequested();

                // Stage 2: Generate questions + distractors + verbatim evidence against locked passages
                stageCalls++;
                var s2Start = Now;
                LlmQuestionsResult qRes;
                try
                {
                    qRes = await split.GenerateQuestions(job.Model, new(job.Level, job.Kind, job.Topic, validTitle, validPassages, questionCount), timeout.Token);
                    totalInput = AddTokens(totalInput, qRes.InputTokens);
                    totalOutput = AddTokens(totalOutput, qRes.OutputTokens);
                    totalThinking = AddTokens(totalThinking, qRes.ThinkingTokens);
                }
                catch (DokkaiProviderException e)
                {
                    await RecordStageUsage(stageCalls, s2Start, "Failed", "ProviderRejected", e.Usage, null, null, null);
                    throw;
                }

                DokkaiQuestion[] validQuestions;
                try
                {
                    validQuestions = DokkaiPolicy.ValidateQuestions(validPassages, qRes.Questions, job.Level, job.Kind);
                    await RecordStageUsage(stageCalls, s2Start, "Succeeded", null, qRes.Usage, qRes.InputTokens, qRes.OutputTokens, qRes.ThinkingTokens);
                }
                catch (ArgumentException qErr)
                {
                    await RecordStageUsage(stageCalls, s2Start, "Failed", ClassifyValidationError(qErr.Message), qRes.Usage, qRes.InputTokens, qRes.OutputTokens, qRes.ThinkingTokens);
                    if (stageCalls >= maxStageCalls || timeout.IsCancellationRequested)
                        throw;

                    // Stage 2b: Targeted question retry keeping the validated passages intact
                    var qFeedback = DokkaiPolicy.RetryValidationFeedback(qErr.Message, job.Level, job.Kind) ?? qErr.Message;
                    stageCalls++;
                    var s2bStart = Now;
                    LlmQuestionsResult qRetryRes;
                    try
                    {
                        qRetryRes = await split.GenerateQuestions(job.Model, new(job.Level, job.Kind, job.Topic, validTitle, validPassages, questionCount, qFeedback), timeout.Token);
                        totalInput = AddTokens(totalInput, qRetryRes.InputTokens);
                        totalOutput = AddTokens(totalOutput, qRetryRes.OutputTokens);
                        totalThinking = AddTokens(totalThinking, qRetryRes.ThinkingTokens);
                    }
                    catch (DokkaiProviderException e)
                    {
                        await RecordStageUsage(stageCalls, s2bStart, "Failed", "ProviderRejected", e.Usage, null, null, null);
                        throw;
                    }

                    try
                    {
                        validQuestions = DokkaiPolicy.ValidateQuestions(validPassages, qRetryRes.Questions, job.Level, job.Kind);
                        await RecordStageUsage(stageCalls, s2bStart, "Succeeded", null, qRetryRes.Usage, qRetryRes.InputTokens, qRetryRes.OutputTokens, qRetryRes.ThinkingTokens);
                    }
                    catch (ArgumentException qRetryErr)
                    {
                        await RecordStageUsage(stageCalls, s2bStart, "Failed", ClassifyValidationError(qRetryErr.Message), qRetryRes.Usage, qRetryRes.InputTokens, qRetryRes.OutputTokens, qRetryRes.ThinkingTokens);
                        throw;
                    }
                }

                result = new LlmDokkaiResult(new DokkaiContent(validTitle, validPassages, validQuestions), totalInput, totalOutput, totalThinking);
                validated = true;
            }
            else
            {
                result = await _llm.Generate(job.Model, new(job.Level, job.Kind, job.Topic, questionCount, targetLength, references, DokkaiPolicy.RetryValidationFeedback(job.Error, job.Level, job.Kind)), timeout.Token);
                providerUsage = result.Usage;
                result = result with
                {
                    Content = DokkaiPolicy.Validate(result.Content, job.Level, job.Kind)
                };
                validated = true;
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            error = cancelled ? "Cancelled" : "Provider timeout.";
            retry = !cancelled && (!useSplitStage || stageCalls < 3);
        }
        catch (DokkaiProviderException e)
        {
            providerUsage = e.Usage;
            errorCode = "ProviderRejected";
            error = e.Message;
            retry = e.Retryable;
            delay = e.DelaySeconds;
        }
        catch (Exception e) when (e is ArgumentException or JsonException or HttpRequestException)
        {
            error = e is JsonException ? "Invalid provider JSON or missing required fields." : e is HttpRequestException ? "Provider network request failed." : "Invalid provider content: " + e.Message;
            retry = useSplitStage ? stageCalls < 2 : job.Calls < 1 + DokkaiPolicy.RetryLimit(settings.Retries);
            if (e is ArgumentException or JsonException)
                delay = Math.Clamp((int)Math.Ceiling(60.0 / settings.RequestsPerMinute), 5, 30);
        }
        finally
        {
            monitorStop.Cancel();
            await monitor;
            if (_usage is not null && !recordedSplitTelemetry)
            {
                telemetryStatus = ct.IsCancellationRequested || cancelled ? "Cancelled" : validated ? "Succeeded" : error == "Provider timeout." ? "TimedOut" : "Failed";
                errorCode ??= error == null ? (validated ? null : "UnexpectedFailure") : error.StartsWith("Invalid provider content: Passage length", StringComparison.Ordinal) ? "LengthRejected" : error.StartsWith("Invalid provider content:", StringComparison.Ordinal) ? "ContentRejected" : telemetryStatus == "TimedOut" ? "Timeout" : telemetryStatus == "Cancelled" ? "Cancelled" : "InvalidResponse";
                await _usage.Record(new(job.Id, job.Id, job.OwnerId, job.Calls, "Dokkai", job.Model, telemetryStatus, errorCode, started, (long)(Now - started).TotalMilliseconds, providerUsage ?? (result is null ? null : new AiProviderUsage(Model: job.Model, InputTokens: result.InputTokens, OutputTokens: result.OutputTokens, ThinkingTokens: result.ThinkingTokens))));
            }
        }

        if (ct.IsCancellationRequested)
            return;
        await _repository.Locked(async () =>
        {
            var current = (await _repository.Jobs(null, ct)).Single(x => x.Id == job.Id);
            _repository.Add(new DokkaiUsage { JobId = job.Id, Model = job.Model, Status = current.Status == "Cancelled" ? "Cancelled" : error ?? "Succeeded", InputTokens = result?.InputTokens, OutputTokens = result?.OutputTokens, ThinkingTokens = result?.ThinkingTokens, CreatedAt = started, DurationMs = (long)(Now - started).TotalMilliseconds });
            if (current.LeaseToken != token || current.Status != "Running")
                return false;
            if (error == null && result != null)
            {
                var content = DokkaiPolicy.Validate(result.Content, job.Level, job.Kind);
                var a = new DokkaiArticle
                {
                    OwnerId = job.OwnerId,
                    Level = job.Level,
                    Kind = job.Kind,
                    Topic = job.Topic,
                    Title = content.Title!,
                    ContentJson = JsonSerializer.Serialize(content, Json),
                    Model = job.Model,
                    PromptVersion = DokkaiPrompt.Version,
                    CreatedAt = Now
                };
                _repository.Add(a);
                current.ArticleId = a.Id;
                current.Status = "Succeeded";
                current.Error = "";
            }
            else
            {
                current.Error = error ?? "Generation failed.";
                current.Status = retry && current.Calls <= DokkaiPolicy.RetryLimit(settings.Retries) && Now.AddSeconds(delay) < current.ExpiresAt ? "Waiting" : "Failed";
                current.NextAt = Now.AddSeconds(delay);
            }

            return true;
        }, ct);
    }
}
