using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.DAL.Repositories;
public sealed class LearningSettingsRepository : ILearningSettingsRepository
{
    private readonly JapaneseAIDbContext db;
    public LearningSettingsRepository(JapaneseAIDbContext context)
    {
        db = context;
    }

    public async Task<LearningSettings?> GetAsync(Guid owner, CancellationToken ct) =>
        db.Set<LearningSettings>().Local.SingleOrDefault(x => x.OwnerId == owner) ?? await db.Set<LearningSettings>().SingleOrDefaultAsync(x => x.OwnerId == owner, ct);
    public void Add(LearningSettings settings) => db.Add(settings);
}
