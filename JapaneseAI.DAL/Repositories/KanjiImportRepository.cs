using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Repositories.Interfaces;
using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.EntityFrameworkCore;
using JapaneseAI.DAL.Entities;

namespace JapaneseAI.DAL.Repositories
{
    public class KanjiImportRepository : IKanjiImportRepository
    {
        private readonly JapaneseAIDbContext _context;

        public KanjiImportRepository(JapaneseAIDbContext context)
        {
            _context = context;
        }

        public async Task<HashSet<string>> GetExistingLiteralsAsync(CancellationToken cancellationToken = default)
        {
            var literals = await _context.Kanjis
                .AsNoTracking()
                .Select(k => k.Literal)
                .ToListAsync(cancellationToken);

            return literals.ToHashSet(StringComparer.Ordinal);
        }

        public async Task SaveBatchAsync(List<Kanji> kanjis, CancellationToken cancellationToken = default)
        {
            if (kanjis.Count == 0)
            {
                return;
            }
            await _context.Kanjis.AddRangeAsync(kanjis, cancellationToken);

            await _context.SaveChangesAsync(cancellationToken);

            _context.ChangeTracker.Clear();
        }
    }
}
