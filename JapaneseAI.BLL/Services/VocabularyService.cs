using JapaneseAI.BLL.DTOs.Vocabulary;
using JapaneseAI.DAL.Entities;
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

        public async Task<List<VocabularySearchResponse>> SearchDetailedAsync(string keyword, int limit = 20, CancellationToken cancellationToken = default, int offset = 0)
        {
            if (string.IsNullOrWhiteSpace(keyword))
            {
                throw new ArgumentException("Search Keyword is required.");
            }

            keyword = keyword.Trim();

            if (keyword.Length > 100)
            {
                throw new ArgumentException("Search Keyword is too long.");
            }

            if (limit < 1 || limit > 50)
                throw new ArgumentOutOfRangeException(nameof(limit));

            var vocabularies = await _repository.SearchDetailedAsync(keyword, limit, cancellationToken, Math.Max(0, offset));

            return vocabularies.Select(v => new VocabularySearchResponse
            {
                Id = v.Id,
                Word = v.Word,
                JlptLevel = v.JlptLevel,
                KanjiForms = v.KanjiForms
                    .OrderBy(k => k.SortOrder)
                    .Select(k => k.Text)
                    .ToList(),

                Readings = v.Readings
                    .OrderBy(r => r.SortOrder)
                    .Select(r => r.Reading)
                    .ToList(),

                Senses = v.Senses
                    .OrderBy(s => s.Order)
                    .Select(s => new VocabularySenseResponse
                {
                    Order = s.Order,
                    EnglishMeanings = s.Glosses
                        .Where(g => g.Language == "eng")
                        .OrderBy(g => g.SortOrder)
                        .Select(g => g.Meaning)
                        .ToList(),

                    VietnameseMeanings = s.Glosses
                        .Where(g => g.Language == "vie")
                        .OrderBy(g => g.SortOrder)
                        .Select(g => g.Meaning)
                        .ToList()
                }).ToList()
            }).ToList();
        }

        public async Task<VocabularySearchResponse?> GetDetailedByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            if (id <= 0)
                return null;
            var v = await _repository.GetDetailedByIdAsync(id, cancellationToken);
            if (v == null)
                return null;
            return MapDetailed(v);
        }

        public async Task<List<VocabularySearchResponse>> GetRelatedAsync(int vocabularyId, int limit = 11,
            int offset = 0, CancellationToken cancellationToken = default)
        {
            if (vocabularyId <= 0 || limit < 1 || limit > 50 || offset < 0)
                throw new ArgumentOutOfRangeException(nameof(vocabularyId));
            var rows = await _repository.GetRelatedAsync(vocabularyId, limit, offset, cancellationToken);
            return rows.Select(MapDetailed).ToList();
        }

        private static VocabularySearchResponse MapDetailed(Vocabulary v)
        {
            return new VocabularySearchResponse
            {
                Id = v.Id,
                Word = v.Word,
                JlptLevel = v.JlptLevel,
                KanjiForms = v.KanjiForms
                    .OrderBy(k => k.SortOrder)
                    .Select(k => k.Text)
                    .ToList(),

                Readings = v.Readings
                    .OrderBy(r => r.SortOrder)
                    .Select(r => r.Reading)
                    .ToList(),

                Senses = v.Senses
                    .OrderBy(s => s.Order)
                    .Select(s => new VocabularySenseResponse
                    {
                        Order = s.Order,
                        EnglishMeanings = s.Glosses
                            .Where(g => g.Language == "eng")
                            .OrderBy(g => g.SortOrder)
                            .Select(g => g.Meaning)
                            .ToList(),

                        VietnameseMeanings = s.Glosses
                            .Where(g => g.Language == "vie")
                            .OrderBy(g => g.SortOrder)
                            .Select(g => g.Meaning)
                            .ToList()
                    }).ToList()
            };
        }
    }
}
