using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.DAL.Repositories;
public sealed class NotebookRepository : INotebookRepository
{
    private readonly JapaneseAIDbContext db;
    public NotebookRepository(JapaneseAIDbContext context)
    {
        db = context;
    }

    public async Task<(List<NotebookEntry> Items, int Total)> PageAsync(Guid owner, string? query, string? kind, string? status, int offset, CancellationToken ct)
    {
        var q = db.Set<NotebookEntry>().AsNoTracking().Where(x => x.OwnerId == owner);
        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.ToUpper();
            q = q.Where(x => (x.Word + " " + x.Reading + " " + x.Vietnamese + " " + x.English).ToUpper().Contains(term));
        }

        if (kind is not null)
            q = q.Where(x => x.Kind == kind);
        if (status is not null)
            q = q.Where(x => x.Status == status);
        var total = await q.CountAsync(ct);
        return (await q.OrderByDescending(x => x.UpdatedAt).Skip(Math.Max(0, offset)).Take(20).ToListAsync(ct), total);
    }

    public Task<NotebookEntry?> GetAsync(Guid owner, Guid id, CancellationToken ct) => db.Set<NotebookEntry>().SingleOrDefaultAsync(x => x.OwnerId == owner && x.Id == id, ct);
    public Task<NotebookEntry?> ByKeyAsync(Guid owner, string key, CancellationToken ct) => db.Set<NotebookEntry>().SingleOrDefaultAsync(x => x.OwnerId == owner && x.Key == key, ct);
    public Task<List<NotebookEntry>> LearningEntriesAsync(Guid owner, string kind, CancellationToken ct) =>
        db.Set<NotebookEntry>().AsNoTracking().Where(x => x.OwnerId == owner && x.Kind == kind && x.Status == "Learning" && x.SourceId != null).ToListAsync(ct);
    public void Add(NotebookEntry entry) => db.Add(entry);
    public void Remove(NotebookEntry entry) => db.Remove(entry);
}
