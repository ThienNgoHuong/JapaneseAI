using JapaneseAI.BLL.DTOs;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.DAL.Repositories.Interfaces;
using System.Text;
using System.Text.Json;

namespace JapaneseAI.BLL.Services
{
    public class ExampleSentenceService : IExampleSentenceService
    {
        private static List<string> Translations(JapaneseAI.DAL.Entities.ExampleSentence sentence, string language) =>
            sentence.Translations.Where(t => t.Language == language && !string.IsNullOrWhiteSpace(t.Text))
                .OrderBy(t => t.TatoebaId).Select(t => t.Text.Trim()).Distinct().ToList();

        private readonly IExampleSentenceRepository _repository;

        public ExampleSentenceService(IExampleSentenceRepository repository)
        {
            _repository = repository;
        }

        public async Task<List<ExampleSentenceDto>> SearchAsync(string keyword, int limit = 5, CancellationToken cancellationToken = default)
        {
            keyword = keyword.Trim().Normalize(NormalizationForm.FormC);

            if (string.IsNullOrWhiteSpace(keyword))
                return new List<ExampleSentenceDto>();

            limit = Math.Clamp(limit, 1, 20);

            var sentences = await _repository.SearchAsync(keyword, limit, cancellationToken);

            return sentences.Select(s =>
            {
                var matchedText = s.Indices
                    .Where(i => i.BaseForm == keyword)
                    .Select(i => i.SurfaceForm ?? i.BaseForm)
                    .Where(text =>
                        !string.IsNullOrWhiteSpace(text) &&
                        s.JapaneseText.Contains(
                            text,
                            StringComparison.Ordinal))
                    .OrderByDescending(text => text.Length)
                    .FirstOrDefault();

                // Nếu không tìm thấy qua chỉ mục,
                // thử tìm chính từ khóa trong câu.
                if (matchedText == null &&
                    s.JapaneseText.Contains(
                        keyword,
                        StringComparison.Ordinal))
                {
                    matchedText = keyword;
                }

                return new ExampleSentenceDto
                {
                    TatoebaId = s.TatoebaId,

                    JapaneseText = s.JapaneseText,

                    VietnameseTranslations = Translations(s, "vie"),
                    EnglishTranslations = Translations(s, "eng"),

                    MatchedText = matchedText,
                    Furigana = string.IsNullOrWhiteSpace(s.FuriganaJson)
                        ? null
                        : JsonSerializer.Deserialize<List<FuriganaPartDto>>( s.FuriganaJson,new JsonSerializerOptions
                        {
                            PropertyNameCaseInsensitive = true
                        }
                    ),
                };
            }).ToList();
        }
    }
}
