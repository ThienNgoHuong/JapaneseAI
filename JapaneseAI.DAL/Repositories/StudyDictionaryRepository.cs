using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.DAL.Repositories;
public sealed class StudyDictionaryRepository : IStudyDictionaryRepository
{
    private readonly JapaneseAIDbContext db;
    public StudyDictionaryRepository(JapaneseAIDbContext context)
    {
        db = context;
    }

    public async Task<List<LearningCandidate>> CandidatesAsync(string subject, int? level, int limit, CancellationToken ct)
    {
        var isNpgsql = db.Database.IsNpgsql();
        if (subject == "kanji")
        {
            var q = db.Kanjis.AsNoTracking().Include(x => x.Meanings).Include(x => x.Readings).Where(x => level == null || x.JlptLevel == level);
            if (isNpgsql)
                q = q.AsSplitQuery();
            var rows = await (isNpgsql ? q.OrderBy(_ => EF.Functions.Random()) : q.OrderBy(x => x.Id)).Take(limit).ToListAsync(ct);
            return rows.Select(MapKanji).ToList();
        }

        var query = db.Vocabularies.AsNoTracking().Include(x => x.Readings).Include(x => x.Senses).ThenInclude(x => x.Glosses).Where(x => level == null || x.JlptLevel == level);
        if (isNpgsql)
            query = query.AsSplitQuery();
        var values = await (isNpgsql ? query.OrderBy(_ => EF.Functions.Random()) : query.OrderBy(x => x.Id)).Take(limit).ToListAsync(ct);
        return values.Select(Map).ToList();
    }

    public async Task<LearningCandidate?> CandidateAsync(string kind, string sourceId, CancellationToken ct)
    {
        if (kind == "vocabulary" && int.TryParse(sourceId, out var id))
        {
            var row = await db.Vocabularies.AsNoTracking().Include(x => x.Readings).Include(x => x.Senses).ThenInclude(x => x.Glosses).SingleOrDefaultAsync(x => x.Id == id, ct);
            return row is null ? null : Map(row);
        }

        if (kind == "kanji")
        {
            var row = await db.Kanjis.AsNoTracking().Include(x => x.Readings).Include(x => x.Meanings).SingleOrDefaultAsync(x => x.Literal == sourceId, ct);
            return row is null ? null : MapKanji(row);
        }

        return null;
    }

    public async Task<List<LearningCandidate>> CandidatesByIdsAsync(string kind, IEnumerable<string> sourceIds, CancellationToken ct)
    {
        var isNpgsql = db.Database.IsNpgsql();
        if (kind == "vocabulary")
        {
            var ids = sourceIds.Select(s => int.TryParse(s, out var id) ? (int?)id : null).Where(x => x.HasValue).Select(x => x!.Value).Distinct().ToArray();
            if (ids.Length == 0)
                return [];
            var query = db.Vocabularies.AsNoTracking().Include(x => x.Readings).Include(x => x.Senses).ThenInclude(x => x.Glosses).Where(x => ids.Contains(x.Id));
            if (isNpgsql)
                query = query.AsSplitQuery();
            return (await query.ToListAsync(ct)).Select(Map).ToList();
        }

        if (kind == "kanji")
        {
            var literals = sourceIds.Where(s => !string.IsNullOrEmpty(s)).Distinct().ToArray();
            if (literals.Length == 0)
                return [];
            var query = db.Kanjis.AsNoTracking().Include(x => x.Readings).Include(x => x.Meanings).Where(x => literals.Contains(x.Literal));
            if (isNpgsql)
                query = query.AsSplitQuery();
            return (await query.ToListAsync(ct)).Select(MapKanji).ToList();
        }

        return [];
    }

    private static LearningCandidate MapKanji(Kanji x) =>
        new("kanji", x.Literal, x.Literal, string.Join('・', x.Readings.Where(r => r.Type == "SinoVietnamese").Select(r => r.Reading)), x.Meanings.Where(m => m.Language == "vie").Select(m => m.Meaning).ToArray(), x.Meanings.Where(m => m.Language == "eng").Select(m => m.Meaning).ToArray(), x.JlptLevel);

    private static LearningCandidate Map(Vocabulary x) =>
        new("vocabulary", x.Id.ToString(), x.Word, string.Join('・', x.Readings.Select(r => r.Reading).DefaultIfEmpty(x.Reading)), x.Senses.SelectMany(s => s.Glosses.Where(g => g.Language == "vie").Select(g => g.Meaning).Concat(s.Language == "vie" ? new[] { s.Meaning } : [])).Distinct().ToArray(), x.Senses.SelectMany(s => s.Glosses.Where(g => g.Language == "eng").Select(g => g.Meaning).Concat(s.Language == "eng" ? new[] { s.Meaning } : [])).DefaultIfEmpty(x.Meaning).Distinct().ToArray(), x.JlptLevel);
}
