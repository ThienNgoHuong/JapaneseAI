using JapaneseAI.BLL.Services;
using JapaneseAI.BLL.DTOs.Learning;
using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Repositories;

namespace JapaneseAI.Tests.Support;
public sealed class LearningTestClient
{
    private readonly LearningSettingsService _learningSettings;
    private readonly NotebookService _notebook;
    private readonly PersonalReadingService _personalReading;
    private readonly SrsService _srs;
    private readonly QuizService _quiz;
    private readonly DashboardService _dashboard;
    public LearningTestClient(JapaneseAIDbContext db, TimeProvider clock)
    {
        var unit = new StudyUnitOfWork(db);
        var settings = new LearningSettingsRepository(db);
        var activities = new StudyActivityRepository(db);
        var dictionary = new StudyDictionaryRepository(db);
        _learningSettings = new LearningSettingsService(settings, unit, activities, clock);
        _notebook = new NotebookService(new NotebookRepository(db), unit, settings, activities, clock, dictionary);
        _personalReading = new PersonalReadingService(new PersonalReadingRepository(db), unit, settings, activities, clock);
        _srs = new SrsService(new SrsRepository(db), unit, settings, activities, clock);
        _quiz = new QuizService(new QuizRepository(db), unit, settings, activities, clock, dictionary, new NotebookRepository(db));
        _dashboard = new DashboardService(new DashboardRepository(db), unit, settings, activities, clock, _srs);
    }

    public Task<LearningSettingsDto> Settings(Guid owner, CancellationToken ct) => _learningSettings.Settings(owner, ct);
    public Task<LearningSettingsDto> SaveSettings(Guid owner, SettingsInput input, CancellationToken ct) => _learningSettings.SaveSettings(owner, input, ct);
    public Task<NotebookPageDto> Notebook(Guid owner, string? q, string? kind, string? status, int offset, CancellationToken ct) => _notebook.Notebook(owner, q, kind, status, offset, ct);
    public Task<NotebookEntryDto> SaveNotebook(Guid owner, Guid? id, NotebookInput input, CancellationToken ct) => _notebook.SaveNotebook(owner, id, input, ct);
    public Task<DeletedDto> DeleteNotebook(Guid owner, Guid id, Guid version, CancellationToken ct) => _notebook.DeleteNotebook(owner, id, version, ct);
    public Task<List<PersonalReadingDto>> Readings(Guid owner, string? filter, CancellationToken ct) => _personalReading.Readings(owner, filter, ct);
    public Task<ReadingResult> Reading(Guid owner, int id, CancellationToken ct) => _personalReading.Reading(owner, id, ct);
    public Task<PersonalReadingDto> SaveReading(Guid owner, int id, ReadingInput input, CancellationToken ct) => _personalReading.SaveReading(owner, id, input, ct);
    public Task<ReviewQueueDto> ReviewQueue(Guid owner, Guid? deck, CancellationToken ct) => _srs.ReviewQueue(owner, deck, ct);
    public Task<SrsReviewDto> Grade(Guid owner, GradeInput input, CancellationToken ct) => _srs.Grade(owner, input, ct);
    public Task<List<ReviewStateDto>> ReviewStates(Guid owner, Guid? deck, CancellationToken ct) => _srs.ReviewStates(owner, deck, ct);
    public Task<SrsStateDto> ChangeState(Guid owner, Guid id, StateInput input, CancellationToken ct) => _srs.ChangeState(owner, id, input, ct);
    public Task<QuizResult> ActiveQuiz(Guid owner, CancellationToken ct) => _quiz.ActiveQuiz(owner, ct);
    public Task<QuizSessionDto> GetQuiz(Guid owner, Guid id, CancellationToken ct) => _quiz.GetQuiz(owner, id, ct);
    public Task<QuizResult> StartQuiz(Guid owner, QuizInput input, CancellationToken ct) => _quiz.StartQuiz(owner, input, ct);
    public Task<QuizSessionDto> AnswerQuiz(Guid owner, Guid id, QuizAnswer input, CancellationToken ct) => _quiz.AnswerQuiz(owner, id, input, ct);
    public Task<DashboardDto> Dashboard(Guid owner, CancellationToken ct) => _dashboard.Dashboard(owner, ct);
}
