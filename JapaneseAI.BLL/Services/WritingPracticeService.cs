using System.Text;
using JapaneseAI.BLL.DTOs.Learning;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;

namespace JapaneseAI.BLL.Services;
public sealed class WritingPracticeService : StudyService, IWritingPracticeService
{
    private readonly IWritingPracticeRepository _repository;
    public WritingPracticeService(
        IWritingPracticeRepository repository,
        IStudyUnitOfWork unitOfWork,
        ILearningSettingsRepository settings,
        IStudyActivityRepository activities,
        TimeProvider clock) : base(unitOfWork, settings, activities, clock)
    {
        _repository = repository;
    }

    private static bool Script(string? script) => script is "hiragana" or "katakana" or "kanji";
    private static WritingAttemptDto View(WritingAttempt x) =>
        new(x.Id, x.Script, x.Symbol, x.Mode, x.DurationSeconds, x.StrokeAttempts, x.Hints, x.CompletedAt);
    public async Task<WritingProgressDto> ProgressAsync(Guid owner, string? script, CancellationToken ct)
    {
        Check(owner != Guid.Empty && (script is null || Script(script)), "Invalid writing script.");
        var settings = await SettingsAsync(owner, ct);
        var data = await _repository.ProgressAsync(owner, script, LocalDate(Now, settings.TimeZone), ct);
        return new(data.Attempts, data.Characters, data.Today, data.Latest is null ? null : View(data.Latest));
    }

    public async Task<WritingAttemptDto> SaveAsync(Guid owner, WritingInput input, CancellationToken ct)
    {
        Check(owner != Guid.Empty && input.OperationId != Guid.Empty && Script(input.Script), "Invalid writing attempt.");
        Check(input.Symbol is not null && input.Symbol.EnumerateRunes().Count() == 1 && input.Symbol.Length <= 8, "Choose a single character.");
        Check(input.Mode is "trace" or "free" && input.DurationSeconds is >= 0 and <= 7200 && input.StrokeAttempts is >= 1 and <= 10000 && input.Hints is >= 0 and <= 10000, "Invalid writing result.");
        return await Write(owner, async () =>
        {
            var prior = await _repository.FindAsync(owner, input.OperationId, ct);
            if (prior is not null)
            {
                if (prior.Script != input.Script || prior.Symbol != input.Symbol || prior.Mode != input.Mode || prior.DurationSeconds != input.DurationSeconds || prior.StrokeAttempts != input.StrokeAttempts || prior.Hints != input.Hints)
                    throw new LearningConflictException("Operation ID already used.");
                return View(prior);
            }

            Check(await _repository.SymbolExistsAsync(input.Script, input.Symbol!, ct), "Character is not in this script.");
            var settings = await SettingsAsync(owner, ct);
            var attempt = new WritingAttempt
            {
                OwnerId = owner,
                OperationId = input.OperationId,
                Script = input.Script,
                Symbol = input.Symbol!,
                Mode = input.Mode,
                DurationSeconds = input.DurationSeconds,
                StrokeAttempts = input.StrokeAttempts,
                Hints = input.Hints,
                CompletedAt = Now,
                LocalDate = LocalDate(Now, settings.TimeZone)
            };
            _repository.Add(attempt);
            await ActivityAsync(owner, "writing:" + input.OperationId, "Writing", attempt.Id.ToString(), input.Symbol!, ct);
            return View(attempt);
        }, ct);
    }
}
