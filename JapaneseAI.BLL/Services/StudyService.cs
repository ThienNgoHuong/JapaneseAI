using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;

namespace JapaneseAI.BLL.Services;
public sealed class LearningMissingException : Exception;
public sealed class LearningConflictException(string message) : Exception(message);
public abstract class StudyService
{
    protected readonly IStudyUnitOfWork _unitOfWork;
    protected readonly ILearningSettingsRepository _settingsRepository;
    protected readonly IStudyActivityRepository _activityRepository;
    protected readonly TimeProvider _clock;
    protected DateTimeOffset Now => _clock.GetUtcNow();

    protected StudyService(
        IStudyUnitOfWork unitOfWork,
        ILearningSettingsRepository settings,
        IStudyActivityRepository activities,
        TimeProvider clock)
    {
        _unitOfWork = unitOfWork;
        _settingsRepository = settings;
        _activityRepository = activities;
        _clock = clock;
    }

    protected async Task<T> Write<T>(Guid owner, Func<Task<T>> operation, CancellationToken ct)
    {
        try
        {
            return await _unitOfWork.ExecuteAsync(owner, async () =>
            {
                if (await _settingsRepository.GetAsync(owner, ct) is null)
                    _settingsRepository.Add(new()
                    {
                        OwnerId = owner
                    });
                return await operation();
            }, ct);
        }
        catch (StudyStorageConflictException)
        {
            throw new LearningConflictException("Data changed. Reload and try again.");
        }
    }

    protected async Task<LearningSettings> SettingsAsync(Guid owner, CancellationToken ct) => await _settingsRepository.GetAsync(owner, ct) ?? new()
    {
        OwnerId = owner
    };
    protected static void Check(bool valid, string message)
    {
        if (!valid)
            throw new ArgumentException(message);
    }

    protected static void Version(Guid? expected, Guid actual)
    {
        if (expected != actual)
            throw new LearningConflictException("Data changed. Reload and try again.");
    }

    protected static DateOnly LocalDate(DateTimeOffset now, string zone) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, TimeZoneInfo.FindSystemTimeZoneById(zone)).DateTime);
    protected async Task ActivityAsync(Guid owner, string key, string kind, string entity, string title, CancellationToken ct)
    {
        if (await _activityRepository.ExistsAsync(owner, key, ct))
            return;
        var settings = await SettingsAsync(owner, ct);
        _activityRepository.Add(new()
        {
            OwnerId = owner,
            Key = key,
            Kind = kind,
            EntityId = entity,
            Title = title,
            OccurredAt = Now,
            LocalDate = LocalDate(Now, settings.TimeZone)
        });
    }
}
