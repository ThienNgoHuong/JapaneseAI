using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.DAL.Repositories;
public sealed class DashboardRepository : IDashboardRepository
{
    private readonly JapaneseAIDbContext db;
    public DashboardRepository(JapaneseAIDbContext context)
    {
        db = context;
    }

    public Task<int> ReviewedAsync(Guid owner, DateOnly date, CancellationToken ct) =>
        db.Set<SrsReview>().Where(x => x.OwnerId == owner && x.LocalDate == date).Select(x => x.CardId).Distinct().CountAsync(ct);
    public Task<int> KnownAsync(Guid owner, CancellationToken ct) => db.Set<NotebookEntry>().CountAsync(x => x.OwnerId == owner && x.Status == "Known", ct);
    public Task<List<StudyActivity>> RecentActivitiesAsync(Guid owner, DateTimeOffset since, CancellationToken ct) =>
        db.Set<StudyActivity>().AsNoTracking().Where(x => x.OwnerId == owner && x.OccurredAt >= since).OrderByDescending(x => x.OccurredAt).ToListAsync(ct);
    public Task<List<PersonalReading>> ContinueAsync(Guid owner, CancellationToken ct) =>
        db.Set<PersonalReading>().AsNoTracking().Where(x => x.OwnerId == owner && x.Status == "InProgress").OrderByDescending(x => x.UpdatedAt).Take(3).ToListAsync(ct);
}
