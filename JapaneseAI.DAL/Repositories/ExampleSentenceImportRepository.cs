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
            var ids = await _context.ExampleSentences.AsNoTracking().Select(x => x.TatoebaId).ToListAsync(cancellationToken);
            return ids.ToHashSet();
        }

        public async Task<int> UpsertEnglishAsync(
            IReadOnlyDictionary<int, Dictionary<int, string>> translations,
            CancellationToken cancellationToken = default)
        {
            // Only enrich existing Japanese sentences; preserve text, indices, furigana and Vietnamese.
            var ids = translations.Keys.ToArray();
            var sentences = await _context.ExampleSentences.Where(s => ids.Contains(s.TatoebaId)).Include(s => s.Translations).ToListAsync(cancellationToken);
            var changed = 0;
            foreach (var sentence in sentences)
                foreach (var (id, text) in translations[sentence.TatoebaId])
                {
                    var existing = sentence.Translations.SingleOrDefault(t => t.TatoebaId == id);
                    if (existing is null)
                    {
                        sentence.Translations.Add(new ExampleTranslation { TatoebaId = id, Text = text, Language = "eng" });
                        changed++;
                    }
                    else if (existing.Language == "eng" && existing.Text != text)
                    {
                        existing.Text = text;
                        changed++;
                    }
                }

            await _context.SaveChangesAsync(cancellationToken);
            _context.ChangeTracker.Clear();
            return changed;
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
