using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.DAL.Repositories
{
    public class ExampleSentenceImportRepository : IExampleSentenceImportRepository
    {
        private readonly JapaneseAIDbContext _context;
        
        public ExampleSentenceImportRepository(JapaneseAIDbContext context)
        {
            _context = context;
        }

        public async Task<HashSet<int>> GetExistingTatoebaIdsAsync(CancellationToken cancellationToken = default)
        {
            var ids = await _context.ExampleSentences
                .AsNoTracking()
                .Select(x => x.TatoebaId)
                .ToListAsync(cancellationToken);

            return ids.ToHashSet();
        }

        public async Task SaveBatchAsync(List<ExampleSentence> sentences, CancellationToken cancellationToken = default)
        {
            if (sentences.Count == 0)
                return;

            await _context.ExampleSentences.AddRangeAsync(sentences, cancellationToken);

            await _context.SaveChangesAsync(cancellationToken);

            _context.ChangeTracker.Clear();
        }
    }
}
