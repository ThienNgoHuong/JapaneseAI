using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.DAL.Repositories
{
    public class VocabularyRepository : IVocabularyRepository
    {
        private readonly JapaneseAIDbContext _context;
        public VocabularyRepository(JapaneseAIDbContext context)
        {
            _context = context;
        }

        public async Task<List<Vocabulary>> SearchAsync(string keyword, CancellationToken cancellationToken = default)
        {
            var escaped = keyword.Replace("\\", "\\\\")
            .Replace("%", "\\%")
            .Replace("_", "\\_");
            var pattern = $"%{escaped}%";
            return await _context.Vocabularies
                .AsNoTracking()
                .Where(v => 
                    EF.Functions.ILike(v.Word,pattern, "\\") ||
                    EF.Functions.ILike(v.Reading,pattern, "\\") ||
                    EF.Functions.ILike(v.Meaning,pattern, "\\"))
                .OrderBy(v => v.Word)
                .Take(50)
                .ToListAsync();
        }

        public async Task<Vocabulary?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            return await _context.Vocabularies
                .AsNoTracking()
                .FirstOrDefaultAsync(v => v.Id == id, cancellationToken);
        }


        public async Task<List<Vocabulary>> SearchDetailedAsync(
            string keyword,
            int limit,
            CancellationToken cancellationToken = default, int offset = 0)
        {
            var escaped = keyword
                .Replace("\\", "\\\\")
                .Replace("%", "\\%")
                .Replace("_", "\\_");

            var pattern = $"%{escaped}%";

           
            var matchingIds = await _context.Vocabularies
                .AsNoTracking()
                .Where(v =>
                    EF.Functions.ILike(v.Word, pattern, "\\") ||
                    EF.Functions.ILike(v.Reading, pattern, "\\") ||
                    EF.Functions.ILike(v.Meaning, pattern, "\\") ||

                    v.KanjiForms.Any(k =>
                        EF.Functions.ILike(k.Text, pattern, "\\")) ||

                    v.Readings.Any(r =>
                        EF.Functions.ILike(r.Reading, pattern, "\\")) ||

                    v.Senses.Any(s =>
                        s.Glosses.Any(g =>
                            EF.Functions.ILike(g.Meaning, pattern, "\\"))))
                .OrderByDescending(v =>
                    v.Word == keyword ||
                    v.Reading == keyword)
                .ThenByDescending(v =>
                    v.KanjiForms.Any(k => k.Text == keyword) ||
                    v.Readings.Any(r => r.Reading == keyword))
                .ThenBy(v => v.Word)
                .ThenBy(v => v.Id)
                .Select(v => v.Id)
                .Skip(Math.Max(0, offset))
                .Take(limit)
                .ToListAsync(cancellationToken);

            if (matchingIds.Count == 0)
            {
                return new List<Vocabulary>();
            }


            var vocabularies = await _context.Vocabularies
                .AsNoTracking()
                .Where(v => matchingIds.Contains(v.Id))
                .Include(v => v.KanjiForms)
                .Include(v => v.Readings)
                .Include(v => v.Senses)
                    .ThenInclude(s => s.Glosses)
                .AsSplitQuery()
                .ToListAsync(cancellationToken);


            var orderMap = matchingIds
                .Select((id, index) => new { id, index })
                .ToDictionary(x => x.id, x => x.index);

            return vocabularies
                .OrderBy(v => orderMap[v.Id])
                .ToList();
        }


        public async Task<List<Vocabulary>> GetRelatedAsync(int vocabularyId, int limit, int offset = 0,
            CancellationToken cancellationToken = default)
        {
            var source = await _context.Vocabularies.AsNoTracking().Include(v => v.Readings)
                .SingleOrDefaultAsync(v => v.Id == vocabularyId, cancellationToken);
            if (source is null) return [];
            var readings = source.Readings.OrderBy(r => r.SortOrder).Select(r => r.Reading)
                .Prepend(source.Reading).Append(source.Word);
            var (matches, score) = VocabularyReadingSimilarity.Build(readings);
            var sourceLength = VocabularyReadingSimilarity.Normalize(source.Reading).Length;
            var ids = await _context.Vocabularies.AsNoTracking()
                .Where(v => v.Id != vocabularyId).Where(matches)
                .OrderByDescending(score)
                .ThenBy(v => Math.Abs(v.Reading.Length - sourceLength))
                .ThenBy(v => v.Word).ThenBy(v => v.Id)
                .Skip(Math.Max(0, offset)).Take(Math.Clamp(limit, 1, 50))
                .Select(v => v.Id).ToListAsync(cancellationToken);
            if (ids.Count == 0) return [];
            var rows = await _context.Vocabularies.AsNoTracking().Where(v => ids.Contains(v.Id))
                .Include(v => v.KanjiForms).Include(v => v.Readings)
                .Include(v => v.Senses).ThenInclude(s => s.Glosses)
                .AsSplitQuery().ToListAsync(cancellationToken);
            var order = ids.Select((id, i) => (id, i)).ToDictionary(x => x.id, x => x.i);
            return rows.OrderBy(v => order[v.Id]).ToList();
        }

        public async Task<Vocabulary?> GetDetailedByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            return await _context.Vocabularies
                .AsNoTracking()
                .AsSplitQuery()
                .Include(v => v.KanjiForms)
                .Include(v => v.Readings)
                .Include(v => v.Senses)
                    .ThenInclude(s => s.Glosses)
                .FirstOrDefaultAsync(v => v.Id == id, cancellationToken);
        }
    }
}
