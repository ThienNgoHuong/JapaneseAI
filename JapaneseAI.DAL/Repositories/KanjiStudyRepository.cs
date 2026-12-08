using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;
namespace JapaneseAI.DAL.Repositories;

public sealed class KanjiStudyRepository : IKanjiStudyRepository

{
    private readonly JapaneseAIDbContext _db;
    public KanjiStudyRepository(JapaneseAIDbContext db)
    {
        _db = db;
    }

    public async Task<KanjiStudyDatabasePage> PageAsync(int level, string query, string sort, int offset, int limit, CancellationToken token)
    {
        var all = _db.Kanjis.AsNoTracking();
        var counts = await all.GroupBy(k => k.JlptLevel >= 1 && k.JlptLevel <= 5 ? k.JlptLevel.Value : 0)
            .Select(g => new { Level = g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Level, x => x.Count, token);
        var filtered = level == 0
            ? all.Where(k => k.JlptLevel == null || k.JlptLevel < 1 || k.JlptLevel > 5)
            : all.Where(k => k.JlptLevel == level);
        if (query.Length > 0)
        {
            var escaped = query.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
            var pattern = "%" + escaped + "%";
            filtered = filtered.Where(k => EF.Functions.ILike(k.Literal, pattern, "\\")
                || k.Readings.Any(r => EF.Functions.ILike(r.Reading, pattern, "\\"))
                || k.Meanings.Any(m => EF.Functions.ILike(m.Meaning, pattern, "\\")));
        }
        var total = query.Length == 0 ? counts.GetValueOrDefault(level) : await filtered.CountAsync(token);
        var ordered = sort == "strokes"
            ? filtered.OrderBy(k => k.StrokeCount > 0 ? k.StrokeCount : int.MaxValue).ThenBy(k => k.Frequency ?? int.MaxValue).ThenBy(k => k.Id)
            : filtered.OrderBy(k => k.Frequency ?? int.MaxValue).ThenBy(k => k.Id);
        var items = await ordered.Skip(offset).Take(limit).Include(k => k.Readings).Include(k => k.Meanings).AsSplitQuery().ToListAsync(token);
        return new(items, total, counts);
    }

    public async Task<(List<Vocabulary> Items, bool HasMore)> VocabularyAsync(string literal, int offset, int limit, CancellationToken token)
    {
        // Search all JMdict written forms, including forms different from the primary Word.
        var priority = JmdictKanjiPriorities.For(literal).Select((id, index) => (id, index)).ToDictionary(x => x.id, x => x.index);
        var candidates = await _db.Vocabularies.AsNoTracking()
            .Where(v => v.Word.Contains(literal) || v.KanjiForms.Any(f => f.Text.Contains(literal)))
            .Select(v => new { v.Id, v.JmdictEntryId, v.JlptLevel, Length = v.Word.Length }).ToListAsync(token);
        // Keep the source priority order; no LLM calls and no changes to the running vocabulary worker.
        var ids = candidates.OrderBy(v => priority.GetValueOrDefault(v.JmdictEntryId ?? -1, int.MaxValue))
            .ThenBy(v => v.JlptLevel == null).ThenByDescending(v => v.JlptLevel)
            .ThenBy(v => v.Length).ThenBy(v => v.Id).Skip(offset).Take(limit + 1).Select(v => v.Id).ToArray();
        var selected = ids.Take(limit).ToArray();
        var rows = await _db.Vocabularies.AsNoTracking().Where(v => selected.Contains(v.Id))
            .Include(v => v.KanjiForms).Include(v => v.Readings)
            .Include(v => v.Senses).ThenInclude(s => s.Glosses).AsSplitQuery().ToListAsync(token);
        return (rows.OrderBy(v => Array.IndexOf(selected, v.Id)).ToList(), ids.Length > limit);
    }
}
