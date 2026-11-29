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

        public async Task<List<Kanji>> SearchAsync(string keyword, int limit, CancellationToken cancellationToken = default, int offset = 0)
        {
            var characters = keyword.EnumerateRunes()
                .Select(r => r.ToString())
                .Distinct()
                .ToList();

            var kanjis = await _context.Kanjis
                .AsNoTracking()
                .Where(k => characters.Contains(k.Literal) || k.Readings.Any(r =>
                                                                    r.Type == "SinoVietnamese" &&
                                                                    EF.Functions.ILike(r.Reading, keyword)
                ))
                .OrderBy(k => k.Frequency ?? int.MaxValue).ThenBy(k => k.Id)
                .Skip(Math.Max(0, offset))
                .Take(limit)
                .Include(k => k.Readings)
                .Include(k => k.Meanings)
                .AsSplitQuery()
                .ToListAsync(cancellationToken);

            return kanjis;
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
