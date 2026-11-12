using JapaneseAI.BLL.DTOs;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.DAL.Repositories.Interfaces;
using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.BLL.Services
{
    public class ExampleSentenceService : IExampleSentenceService
    {
        private readonly IExampleSentenceRepository _repository;

        public ExampleSentenceService(IExampleSentenceRepository repository)
        {
            _repository = repository;
        }

        public async Task<List<ExampleSentenceDto>> SearchAsync(string keyword, int limit = 5, CancellationToken cancellationToken = default)
        {
            keyword = keyword.Trim();

            if (string.IsNullOrWhiteSpace(keyword))
                return new List<ExampleSentenceDto>();

            limit = Math.Clamp(limit, 1, 20);

            var sentences = await _repository.SearchAsync(keyword, limit, cancellationToken);

            return sentences.Select(s => new ExampleSentenceDto
            {
                TatoebaId = s.TatoebaId,
                JapaneseText = s.JapaneseText,
                VietnameseTranslations = s.Translations
                    .OrderBy(t => t.TatoebaId)
                    .Select(t => t.VietnameseText)
                    .Distinct()
                    .ToList()
            }).ToList();
        }
    }
}
