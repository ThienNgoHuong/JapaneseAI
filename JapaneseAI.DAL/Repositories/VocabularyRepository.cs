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
    }
}
