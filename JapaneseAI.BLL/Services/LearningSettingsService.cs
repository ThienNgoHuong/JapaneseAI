using System.Text;
using System.Text.Json;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.BLL.DTOs.Learning;

namespace JapaneseAI.BLL.Services;
public sealed class LearningSettingsService : StudyService, ILearningSettingsService
{
    private readonly ILearningSettingsRepository _repository;
    public LearningSettingsService(
        ILearningSettingsRepository repository,
        IStudyUnitOfWork unitOfWork,
        IStudyActivityRepository activities,
        TimeProvider clock) : base(unitOfWork, repository, activities, clock)
    {
        _repository = repository;
    }

    public async Task<LearningSettingsDto> Settings(Guid owner, CancellationToken ct) => (await _repository.GetAsync(owner, ct) ?? new LearningSettings
    {
        OwnerId = owner
    }

    ).ToDto();
    public async Task<LearningSettingsDto> SaveSettings(Guid owner, SettingsInput input, CancellationToken ct)
    {
        Check(input.DailyGoal is >= 1 and <= 500 && input.NewCardsPerDay is >= 0 and <= 100, "Invalid learning limits.");
        try
        {
            _ = TimeZoneInfo.FindSystemTimeZoneById(input.TimeZone);
        }
        catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            throw new ArgumentException("Invalid time zone.");
        }

        return await Write(owner, async () =>
        {
            var settings = await _repository.GetAsync(owner, ct) ?? throw new LearningMissingException();
            Version(input.Version, settings.Version);
            settings.DailyGoal = input.DailyGoal;
            settings.NewCardsPerDay = input.NewCardsPerDay;
            settings.TimeZone = input.TimeZone;
            settings.Version = Guid.NewGuid();
            return settings.ToDto();
        }, ct);
    }
}
