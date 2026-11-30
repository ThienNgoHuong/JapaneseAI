using JapaneseAI.BLL.DTOs;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.BLL.Services
{
    public class KanjiService : IKanjiService
    {
        private readonly IKanjiRepository _repository;

        public KanjiService(IKanjiRepository repository)
        {
            _repository = repository;
        }


       public async Task<List<KanjiDto>> SearchAsync(string keyword, int limit = 20, CancellationToken cancellationToken = default, int offset = 0)
        {
            if (string.IsNullOrWhiteSpace(keyword))
                return [];

            keyword = keyword.Normalize(NormalizationForm.FormC);
            limit = Math.Clamp(limit, 1, 100);

            var kanjis = await _repository.SearchAsync(keyword, limit, cancellationToken, Math.Max(0, offset));

            var order = keyword.EnumerateRunes()
                .Select(r => r.ToString())
                .Distinct()
                .Select((literal, index) => new { literal, index })
                .ToDictionary(x => x.literal, x => x.index);

            return kanjis.OrderBy(k => order.GetValueOrDefault(k.Literal, int.MaxValue))
                .ThenBy(k => k.Frequency ?? int.MaxValue)
                .Select(MapToDto)
                .ToList();
        }

        public async Task<KanjiDto?> GetByLiteralAsync(string literal, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(literal))
                return null;

            var kanji = await _repository.GetByLiteralAsync(literal.Trim(), cancellationToken);

            return kanji == null ? null : MapToDto(kanji);
        }

        internal static KanjiDto MapToDto(Kanji kanji)
        {
            return new KanjiDto
            {
                Literal = kanji.Literal,
                StrokeCount = kanji.StrokeCount,
                Grade = kanji.Grade,
                JlptLevel = kanji.JlptLevel,
                Frequency = kanji.Frequency,

                OnReadings = kanji.Readings
                    .Where(r => r.Type == "On")
                    .Select(r => r.Reading)
                    .Distinct()
                    .ToList(),

                KunReadings = kanji.Readings
                    .Where(r => r.Type == "Kun")
                    .Select(r => r.Reading)
                    .Distinct()
                    .ToList(),

                NanoriReadings = kanji.Readings
                    .Where(r => r.Type == "Nanori")
                    .Select(r => r.Reading)
                    .Distinct()
                    .ToList(),

                SinoVietnameseReadings = kanji.Readings
                    .Where(r => r.Type == "SinoVietnamese")
                    .Select(r => r.Reading)
                    .Distinct()
                    .ToList(),

                EnglishMeanings = kanji.Meanings
                    .Where(m => m.Language == "eng")
                    .Select(m => m.Meaning)
                    .Distinct()
                    .ToList(),

                VietnameseMeanings = kanji.Meanings
                    .Where(m => m.Language == "vie")
                    .Select(m => m.Meaning)
                    .Distinct()
                    .ToList()
            };
        }
    }

}

