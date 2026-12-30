using JapaneseAI.DAL.Entities;

namespace JapaneseAI.DAL.Repositories.Interfaces;
public interface IDashboardRepository
{
    Task<int> ReviewedAsync(Guid owner, DateOnly date, CancellationToken ct);
    Task<int> KnownAsync(Guid owner, CancellationToken ct);
    Task<List<StudyActivity>> RecentActivitiesAsync(Guid owner, DateTimeOffset since, CancellationToken ct);
    Task<List<PersonalReading>> ContinueAsync(Guid owner, CancellationToken ct);
}
