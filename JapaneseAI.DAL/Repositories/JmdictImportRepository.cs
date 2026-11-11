using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.DAL.Repositories;

public class JmdictImportRepository : IJmdictImportRepository
{
    private readonly JapaneseAIDbContext _context;

    public JmdictImportRepository(JapaneseAIDbContext context)
    {
        _context = context;
    }

    public async Task<int> SaveBatchAsync(List<Vocabulary> entries, CancellationToken cancellationToken = default)
    {
        var ids = entries
            .Where(x => x.JmdictEntryId.HasValue)
            .Select(x => x.JmdictEntryId!.Value)
            .ToList();

        var existingIds = await _context.Vocabularies
            .AsNoTracking()
            .Where(x => x.JmdictEntryId.HasValue &&
                        ids.Contains(x.JmdictEntryId.Value))
            .Select(x => x.JmdictEntryId!.Value)
            .ToListAsync(cancellationToken);

        var existing = existingIds.ToHashSet();

        var newEntries = entries
            .Where(x => x.JmdictEntryId.HasValue &&
                        !existing.Contains(x.JmdictEntryId.Value))
            .ToList();

        if (newEntries.Count == 0)
            return 0;

        await _context.Vocabularies.AddRangeAsync(
            newEntries, cancellationToken);

        await _context.SaveChangesAsync(cancellationToken);

        _context.ChangeTracker.Clear();

        return newEntries.Count;
    }
}