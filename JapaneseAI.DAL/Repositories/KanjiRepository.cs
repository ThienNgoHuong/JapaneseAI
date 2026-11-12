using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.DAL.Repositories
{
    public class KanjiRepository : IKanjiRepository
    {
        private readonly JapaneseAIDbContext _context;

        public KanjiRepository(JapaneseAIDbContext context)
        {
            _context = context;
        }

        public async Task<List<Kanji>> SearchAsync(string keyword, int limit, CancellationToken cancellationToken = default)
        {
            var characters = keyword.EnumerateRunes()
                .Select(r => r.ToString())
                .Distinct()
                .ToList();

            return await _context.Kanjis
                .AsNoTracking()
                .Where(k => characters.Contains(k.Literal))
                .Include(k => k.Readings)
                .Include(k => k.Meanings)
                .AsSplitQuery()
                .Take(limit)
                .ToListAsync(cancellationToken);
        }

        public async Task<Kanji?> GetByLiteralAsync(string literal, CancellationToken cancellationToken = default)
        {
            return await _context.Kanjis
                .AsNoTracking()
                .Include(k => k.Readings)
                .Include(k => k.Meanings)
                .AsSplitQuery()
                .FirstOrDefaultAsync(k => k.Literal == literal, cancellationToken);
        }
    }
}
