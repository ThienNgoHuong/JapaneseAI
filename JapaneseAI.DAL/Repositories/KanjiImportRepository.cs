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


        public async Task<int> AddSinoVietnameseReadingsAsync(Dictionary<string, List<string>> readings, CancellationToken cancellationToken = default)
        {
            if (readings.Count == 0)
                return 0;

            var literals = readings.Keys.ToList();

            var kanjis = await _context.Kanjis
                .Where(k => literals.Contains(k.Literal))
                .Include(k => k.Readings)
                .ToListAsync(cancellationToken);

            var addedCount = 0;

            foreach (var kanji in kanjis)
            {
                var existing = kanji.Readings
                    .Where(r => r.Type == "SinoVietnamese")
                    .Select(r => r.Reading)
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

                foreach (var reading in readings[kanji.Literal])
                {
                    if (!existing.Add(reading))
                        continue;

                    kanji.Readings.Add(new KanjiReading
                    {
                        Type = "SinoVietnamese",
                        Reading = reading
                    });

                    addedCount++;
                }
            }

            await _context.SaveChangesAsync(cancellationToken);
            _context.ChangeTracker.Clear();

            return addedCount;
        }

    }
}
