using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.DAL.Repositories;

public sealed class GrammarRepository : IGrammarRepository

{
    private readonly JapaneseAIDbContext _db;
    public GrammarRepository(JapaneseAIDbContext db)
    {
        _db = db;
    }

    public Task<Dictionary<int, int>> LevelsAsync(CancellationToken token = default) =>
        _db.GrammarPoints.AsNoTracking().GroupBy(g => g.JlptLevel)
            .Select(g => new { Level = g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Level, g => g.Count, token);

    public async Task<(List<GrammarPoint> Items, int Total)> SearchAsync(int? level, string query, int page, int pageSize,
        CancellationToken token = default)
    {
        var points = _db.GrammarPoints.AsNoTracking().AsQueryable();
        if (level.HasValue) points = points.Where(g => g.JlptLevel == level.Value);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var pattern = "%" + query.Trim().Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            points = points.Where(g => EF.Functions.ILike(g.Title, pattern, "\\") ||
                EF.Functions.ILike(g.ShortExplanation, pattern, "\\") || EF.Functions.ILike(g.Formation, pattern, "\\"));
        }
        var total = await points.CountAsync(token);
        var items = await points.OrderByDescending(g => g.JlptLevel).ThenBy(g => g.SortOrder).ThenBy(g => g.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).Include(g => g.Examples).AsSplitQuery().ToListAsync(token);
        return (items, total);
    }

    public Task<GrammarPoint?> GetAsync(int id, CancellationToken token = default) =>
        _db.GrammarPoints.AsNoTracking().Include(g => g.Examples).SingleOrDefaultAsync(g => g.Id == id, token);
}
