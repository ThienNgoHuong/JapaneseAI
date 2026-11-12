using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.DAL.Repositories;

public class ExampleSentenceRepository : IExampleSentenceRepository
{
    private readonly JapaneseAIDbContext _context;

    public ExampleSentenceRepository(JapaneseAIDbContext context)
    {
        _context = context;
    }

    public async Task<List<ExampleSentence>> SearchAsync(
        string keyword,
        int limit,
        CancellationToken cancellationToken = default)
    {

        var indexedSentences = await _context.ExampleSentences
            .AsNoTracking()
            .Where(s => s.Indices.Any(i => i.BaseForm == keyword))
            .OrderBy(s => s.JapaneseText.Length)
            .ThenBy(s => s.TatoebaId)
            .Take(limit)
            .Include(s => s.Translations)
            .Include(s => s.Indices.Where(i => i.BaseForm == keyword))
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

        if (indexedSentences.Count >= limit)
            return indexedSentences;

        var remaining = limit - indexedSentences.Count;

        var existingIds = indexedSentences
            .Select(s => s.Id)
            .ToList();
        var pattern = "%" +
            keyword.Replace("\\", "\\\\")
                   .Replace("%", "\\%")
                   .Replace("_", "\\_") +
            "%";

        var fallbackSentences = await _context.ExampleSentences
            .AsNoTracking()
            .Where(s => !existingIds.Contains(s.Id) && EF.Functions.Like(s.JapaneseText, pattern, "\\"))
            .OrderBy(s => s.JapaneseText.Length)
            .ThenBy(s => s.TatoebaId)
            .Take(remaining)
            .Include(s => s.Translations)
            .Include(s => s.Indices.Where(i => i.BaseForm == keyword))
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

        indexedSentences.AddRange(fallbackSentences);

        return indexedSentences;
    }
}