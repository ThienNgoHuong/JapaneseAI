using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.DAL.Repositories
{
    public class ExampleSentenceIndexImportRepository : IExampleSentenceIndexImportRepository
    {
        private readonly JapaneseAIDbContext _context;

        public ExampleSentenceIndexImportRepository(JapaneseAIDbContext context)
        {
            _context = context;
        }

        public async Task<Dictionary<int, int>> GetSentenceIdsAsync(
        CancellationToken cancellationToken = default)
        {
            return await _context.ExampleSentences
                .AsNoTracking()
                .ToDictionaryAsync(
                    s => s.TatoebaId,
                    s => s.Id,
                    cancellationToken);
        }

        public async Task<HashSet<int>> GetIndexedSentenceIdsAsync(CancellationToken cancellationToken = default)
        {
            var ids = await _context.ExampleSentenceIndices
                .AsNoTracking()
                .Select(x => x.ExampleSentenceId)
                .Distinct()
                .ToListAsync(cancellationToken);

            return ids.ToHashSet();
        }

        public async Task SaveBatchAsync(List<ExampleSentenceIndex> indices, CancellationToken cancellationToken = default)
        {
            await _context.ExampleSentenceIndices.AddRangeAsync(indices, cancellationToken);

            await _context.SaveChangesAsync(cancellationToken);

            _context.ChangeTracker.Clear();
        }
    }
}
