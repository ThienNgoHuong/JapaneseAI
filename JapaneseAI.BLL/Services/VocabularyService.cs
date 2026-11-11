using JapaneseAI.BLL.DTOs.Vocabulary;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.DAL.Repositories.Interfaces;
using System;
using System.Collections.Generic;
using System.Diagnostics.Tracing;
using System.Text;

namespace JapaneseAI.BLL.Services
{
    public class VocabularyService : IVocabularyService
    {
        private readonly IVocabularyRepository _repository;
        public VocabularyService(IVocabularyRepository repository)
        {
            _repository = repository;
        }
        public async Task<List<VocabularyResponse>> SearchAsync(string keyword, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(keyword))
                throw new ArgumentException("Search Keyword is required");

            keyword = keyword.Trim();

            if (keyword.Length > 100)
                throw new ArgumentException("Search Keyword is too long");

            var vocabularies = await _repository.SearchAsync(keyword, cancellationToken);

            return vocabularies.Select(v => new VocabularyResponse
            {
                Id = v.Id,
                Word = v.Word,
                Reading = v.Reading,
                Meaning = v.Meaning,
                JlptLevel = v.JlptLevel
            }).ToList();
        }

        public async Task<VocabularyResponse?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            if (id <= 0)
                return null;
            var vocabulary = await _repository.GetByIdAsync(id, cancellationToken);
            if (vocabulary == null)
                return null;
            return new VocabularyResponse
            {
                Id = vocabulary.Id,
                Word = vocabulary.Word,
                Reading = vocabulary.Reading,
                Meaning = vocabulary.Meaning,
                JlptLevel = vocabulary.JlptLevel
            };
        }
    }
}
