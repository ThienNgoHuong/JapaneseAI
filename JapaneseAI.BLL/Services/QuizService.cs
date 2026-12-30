using System.Text;
using System.Text.Json;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.BLL.DTOs.Learning;

namespace JapaneseAI.BLL.Services;
public sealed class QuizService : StudyService, IQuizService
{
    private readonly IQuizRepository _repository;
    private readonly IStudyDictionaryRepository _dictionary;
    private readonly INotebookRepository _notebook;
    public QuizService(
        IQuizRepository repository,
        IStudyUnitOfWork unitOfWork,
        ILearningSettingsRepository settings,
        IStudyActivityRepository activities,
        TimeProvider clock,
        IStudyDictionaryRepository dictionary,
        INotebookRepository notebook) : base(unitOfWork, settings, activities, clock)
    {
        _repository = repository;
        _dictionary = dictionary;
        _notebook = notebook;
    }

    private static List<QuizQuestion> Questions(QuizSession s) => JsonSerializer.Deserialize<List<QuizQuestion>>(s.QuestionsJson)!;
    private static QuizSessionDto QuizView(QuizSession s)
    {
        var qs = Questions(s);
        return new(s.Id, s.Subject, s.Mode, s.Level, s.Source, s.Language, s.Status, s.Version, qs.Count, qs.Count(x => x.Answer == x.Correct), qs.Select(x => new QuizQuestionDto(x.Prompt, x.Kind, x.SourceId, x.Options, x.Answer, x.Answer.HasValue || s.Status != "Active" ? (int?)x.Correct : null)).ToArray());
    }

    public async Task<QuizResult> ActiveQuiz(Guid owner, CancellationToken ct)
    {
        var q = await _repository.ActiveAsync(owner, ct);
        return q is null ? new NoActiveQuizDto() : QuizView(q);
    }

    public async Task<QuizSessionDto> GetQuiz(Guid owner, Guid id, CancellationToken ct) => QuizView(await _repository.GetAsync(owner, id, ct) ?? throw new LearningMissingException());
    public async Task<QuizResult> StartQuiz(Guid owner, QuizInput input, CancellationToken ct)
    {
        Check(input.Subject is "vocabulary" or "kanji" && input.Mode is "meaning" or "reading" && input.Level is >= 0 and <= 5 && input.Source is "dictionary" or "notebook" && input.Language is "vi" or "en" && input.Count is 5 or 10 or 20, "Invalid quiz settings.");
        Check(input.Subject != "kanji" || input.Mode == "meaning", "Kanji quiz supports meanings.");
        if (!input.AbandonActive)
        {
            var existing = await _repository.ActiveAsync(owner, ct);
            if (existing is not null)
                return QuizView(existing);
        }

        List<LearningCandidate> pool;
        if (input.Source == "notebook")
        {
            var entries = await _notebook.LearningEntriesAsync(owner, input.Subject, ct);
            var sourceIds = entries.Where(e => !string.IsNullOrEmpty(e.SourceId)).Select(e => e.SourceId!).ToArray();
            pool = (await _dictionary.CandidatesByIdsAsync(input.Subject, sourceIds, ct))
                .Where(c => input.Level == 0 || c.Level == input.Level)
                .ToList();
        }
        else
        {
            pool = await _dictionary.CandidatesAsync(input.Subject, input.Level == 0 ? null : input.Level, 600, ct);
        }

        string[] Answers(LearningCandidate c)
        {
            if (input.Mode == "reading")
                return c.Reading.Split('・', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var a = input.Language == "vi" ? c.Vietnamese : c.English;
            return (a.Any(x => !string.IsNullOrWhiteSpace(x)) ? a : input.Language == "vi" ? c.English : c.Vietnamese).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }

        string Effective(LearningCandidate c) =>
            input.Mode == "reading" ? "reading" : input.Language == "vi" ? (c.Vietnamese.Any(x => !string.IsNullOrWhiteSpace(x)) ? "vi" : "en") : (c.English.Any(x => !string.IsNullOrWhiteSpace(x)) ? "en" : "vi");
        var usable = pool.Select(c => (c, answers: Answers(c))).Where(x => x.answers.Length > 0).ToArray();
        var questions = new List<QuizQuestion>();
        foreach (var target in usable.OrderBy(_ => Random.Shared.Next()))
        {
            var distractors = usable.Where(x => Effective(x.c) == Effective(target.c) && x.c.Word != target.c.Word && !x.answers.Intersect(target.answers, StringComparer.OrdinalIgnoreCase).Any()).Select(x => x.answers[0]).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(_ => Random.Shared.Next()).Take(3).ToArray();
            if (distractors.Length < 3)
                continue;
            var options = distractors.Append(target.answers[0]).OrderBy(_ => Random.Shared.Next()).ToArray();
            questions.Add(new()
            {
                Prompt = target.c.Word,
                Kind = target.c.Kind,
                SourceId = target.c.SourceId,
                Options = options,
                Correct = Array.IndexOf(options, target.answers[0])
            });
        }

        return await Write<QuizResult>(owner, async () =>
        {
            var active = await _repository.ActiveAsync(owner, ct);
            if (active is not null && (!input.AbandonActive || input.ActiveId != active.Id))
                return QuizView(active);
            if (questions.Count < input.Count)
                return new QuizAvailabilityDto(questions.Count, input.Count);
            if (active is not null)
            {
                active.Status = "Abandoned";
                active.Version = Guid.NewGuid();
            }

            var session = new QuizSession
            {
                OwnerId = owner,
                Subject = input.Subject,
                Mode = input.Mode,
                Level = input.Level,
                Source = input.Source,
                Language = input.Language,
                CreatedAt = Now,
                QuestionsJson = JsonSerializer.Serialize(questions.Take(input.Count))
            };
            _repository.Add(session);
            return QuizView(session);
        }, ct);
    }

    public Task<QuizSessionDto> AnswerQuiz(Guid owner, Guid id, QuizAnswer input, CancellationToken ct) => Write(owner, async () =>
    {
        Check(input.OperationId != Guid.Empty, "Operation ID required.");
        var s = await _repository.GetAsync(owner, id, ct) ?? throw new LearningMissingException();
        var qs = Questions(s);
        var prior = qs.FirstOrDefault(x => x.OperationId == input.OperationId);
        if (prior is not null)
        {
            Check(input.Index == qs.IndexOf(prior) && input.Choice == prior.Answer, "Operation ID already used.");
            return QuizView(s);
        }

        Version(input.Version, s.Version);
        Check(s.Status == "Active" && input.Index >= 0 && input.Index < qs.Count && input.Choice is >= 0 and <= 3, "Invalid answer.");
        var question = qs[input.Index];
        Check(question.Answer is null && input.Index == qs.FindIndex(x => x.Answer is null), "This answer is locked.");
        question.Answer = input.Choice;
        question.OperationId = input.OperationId;
        s.QuestionsJson = JsonSerializer.Serialize(qs);
        s.Version = Guid.NewGuid();
        if (qs.All(x => x.Answer.HasValue))
        {
            s.Status = "Completed";
            s.CompletedAt = Now;
            await ActivityAsync(owner, "quiz:" + s.Id, "Quiz", s.Id.ToString(), $"{s.Subject} {(s.Level == 0 ? "All levels" : "N" + s.Level)}: {qs.Count(x => x.Answer == x.Correct)}/{qs.Count}", ct);
        }

        return QuizView(s);
    }, ct);
}
