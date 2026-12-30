using JapaneseAI.DAL.Entities;

namespace JapaneseAI.DAL.Repositories.Interfaces;
public interface IStudyActivityRepository
{
    Task<bool> ExistsAsync(Guid owner, string key, CancellationToken ct);
    Task<List<DateOnly>> DatesAsync(Guid owner, CancellationToken ct);
    void Add(StudyActivity activity);
}
