using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.DAL.Repositories;
public sealed class ReadingRepository : IReadingRepository
{
    private readonly JapaneseAIDbContext _db;
    public ReadingRepository(JapaneseAIDbContext db)
    {
        _db = db;
    }

    public async Task<List<(ReadingSource Source, int Count)>> SourcesAsync(CancellationToken token)
    {
        var rows = await _db.ReadingSources.AsNoTracking().OrderBy(s => s.Id).Select(s => new { Source = s, Count = _db.ReadingArticles.Count(a => a.ReadingSourceId == s.Id) }).ToListAsync(token);
        return rows.Select(r => (r.Source, r.Count)).ToList();
    }

    public async Task<(List<ReadingArticle> Items, int Total)> SearchAsync(string source, string query, string length, int page, int pageSize, CancellationToken token)
    {
        var rows = _db.ReadingArticles.AsNoTracking().AsQueryable();
        if (source.Length > 0)
            rows = rows.Where(a => a.Source.Key == source);
        if (length == "short")
            rows = rows.Where(a => a.CharacterCount < 2000);
        if (length == "medium")
            rows = rows.Where(a => a.CharacterCount >= 2000 && a.CharacterCount < 6000);
        if (length == "long")
            rows = rows.Where(a => a.CharacterCount >= 6000);
        if (query.Length > 0)
        {
            var pattern = "%" + query.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            rows = rows.Where(a => EF.Functions.ILike(a.Title, pattern, "\\") || EF.Functions.ILike(a.Author, pattern, "\\"));
        }

        var total = await rows.CountAsync(token);
        var items = await rows.OrderBy(a => a.Id).Skip((page - 1) * pageSize).Take(pageSize).Include(a => a.Source).Include(a => a.Media.Where(m => m.Status == "Downloaded")).AsSplitQuery().ToListAsync(token);
        return (items, total);
    }

    public Task<ReadingArticle?> GetAsync(int id, CancellationToken token) =>
        _db.ReadingArticles.AsNoTracking().Include(a => a.Source).Include(a => a.Sections).Include(a => a.Media).AsSplitQuery().SingleOrDefaultAsync(a => a.Id == id, token);
    public Task<ReadingMedia?> MediaAsync(int id, CancellationToken token) =>
        _db.ReadingMedia.AsNoTracking().SingleOrDefaultAsync(m => m.Id == id && m.Status == "Downloaded", token);
}
