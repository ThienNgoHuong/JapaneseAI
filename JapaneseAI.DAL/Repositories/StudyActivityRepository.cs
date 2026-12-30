using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.DAL.Repositories;
public sealed class StudyActivityRepository : IStudyActivityRepository
{
    private readonly JapaneseAIDbContext db;
    public StudyActivityRepository(JapaneseAIDbContext context)
    {
        db = context;
    }

    public Task<bool> ExistsAsync(Guid owner, string key, CancellationToken ct) => db.Set<StudyActivity>().AnyAsync(x => x.OwnerId == owner && x.Key == key, ct);
    public Task<List<DateOnly>> DatesAsync(Guid owner, CancellationToken ct) =>
        db.Set<StudyActivity>().Where(x => x.OwnerId == owner).Select(x => x.LocalDate).Distinct().ToListAsync(ct);
    public void Add(StudyActivity activity) => db.Add(activity);
}
