using System.Text;
using System.Text.Json;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.BLL.DTOs.Learning;

namespace JapaneseAI.BLL.Services;
public sealed class DashboardService : StudyService, IDashboardService
{
    private readonly IDashboardRepository _repository;
    private readonly ISrsService _srs;
    public DashboardService(
        IDashboardRepository repository,
        IStudyUnitOfWork unitOfWork,
        ILearningSettingsRepository settings,
        IStudyActivityRepository activities,
        TimeProvider clock,
        ISrsService srs) : base(unitOfWork, settings, activities, clock)
    {
        _repository = repository;
        _srs = srs;
    }

    public async Task<DashboardDto> Dashboard(Guid owner, CancellationToken ct)
    {
        var settings = await SettingsAsync(owner, ct);
        var today = LocalDate(Now, settings.TimeZone);
        var dates = (await _activityRepository.DatesAsync(owner, ct)).ToHashSet();
        var day = dates.Contains(today) ? today : today.AddDays(-1);
        var streak = 0;
        while (dates.Contains(day))
        {
            streak++;
            day = day.AddDays(-1);
        }

        var queue = await _srs.ReviewQueue(owner, null, ct);
        var activities = await _repository.RecentActivitiesAsync(owner, Now.AddDays(-40), ct);
        return new(settings.ToDto(), queue.Due, queue.NewAvailable, await _repository.ReviewedAsync(owner, today, ct), streak, await _repository.KnownAsync(owner, ct), Enumerable.Range(0, 30).Select(i => today.AddDays(-29 + i)).Select(date => new ActivityDayDto(date, activities.Count(x => x.LocalDate == date))).ToArray(), activities.Take(50).Select(x => x.ToDto()).ToArray(), (await _repository.ContinueAsync(owner, ct)).Select(x => x.ToDto()).ToArray());
    }
}
