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

        public async Task<List<Vocabulary>> SearchDetailedAsync(string keyword, int limit, CancellationToken cancellationToken = default)
        {
            var escaped = keyword
                .Replace("\\", "\\\\")
                .Replace("%", "\\%")
                .Replace("_", "\\_");

            var pattern = $"%{escaped}%";

            return await _context.Vocabularies
                .AsNoTracking()
                .AsSplitQuery()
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
                .Include(v => v.KanjiForms)
                .Include(v => v.Readings)
                .Include(v => v.Senses)
                    .ThenInclude(s => s.Glosses)
                .OrderBy(v => v.Word)
                .Take(limit)
                .ToListAsync(cancellationToken);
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
