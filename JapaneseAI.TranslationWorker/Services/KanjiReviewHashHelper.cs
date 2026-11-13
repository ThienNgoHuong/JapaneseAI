
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace JapaneseAI.TranslationWorker.Services;

public static class KanjiReviewHashHelper
{
    public static string Compute(
        string kanji,
        IEnumerable<string> englishMeanings,
        IEnumerable<string> vietnameseMeanings)
    {
        ArgumentNullException.ThrowIfNull(kanji);
        ArgumentNullException.ThrowIfNull(englishMeanings);
        ArgumentNullException.ThrowIfNull(vietnameseMeanings);

        var source = new
        {
            Version = 1,
            Kanji = kanji.Normalize(NormalizationForm.FormC),
            EnglishMeanings = englishMeanings
                .Select(NormalizeMeaning)
                .ToArray(),
            VietnameseMeanings = vietnameseMeanings
                .Select(NormalizeMeaning)
                .ToArray()
        };

        var json = JsonSerializer.Serialize(source);

        var bytes = SHA256.HashData(
            Encoding.UTF8.GetBytes(json));

        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static string NormalizeMeaning(string meaning)
    {
        return (meaning ?? string.Empty)
            .Trim()
            .Normalize(NormalizationForm.FormC);
    }
}
