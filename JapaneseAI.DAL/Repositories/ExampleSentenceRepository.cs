using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.DAL.Repositories
{
    public class ExampleSentenceRepository : IExampleSentenceRepository
    {
        private readonly JapaneseAIDbContext _context;

        public ExampleSentenceRepository(JapaneseAIDbContext context)
        {
            _context = context;
        }

        public async Task<List<ExampleSentence>> SearchAsync(string keyword, int limit, CancellationToken cancellationToken = default)
        {
            var pattern = "%" +
                keyword.Replace("\\", "\\\\")
                       .Replace("%", "\\%")
                       .Replace("_", "\\_") + "%";

            return await _context.ExampleSentences
                .AsNoTracking()
                .Where(s => EF.Functions.Like(
                    s.JapaneseText,
                    pattern,
                    "\\"))
                .OrderBy(s => s.JapaneseText.Length)
                .ThenBy(s => s.TatoebaId)
                .Take(limit)
                .Include(s => s.Translations)
                .AsSplitQuery()
                .ToListAsync(cancellationToken);
        }
    }
}
