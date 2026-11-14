
using JapaneseAI.TranslationWorker.Models;

namespace JapaneseAI.TranslationWorker.Services;

public static class KanjiMeaningCoverageValidator
{
    public static KanjiMeaningCoverageResult Validate(
        int kanjiId,
        string kanji,
        IReadOnlyList<string> englishMeanings,
        IReadOnlyList<string> vietnameseMeanings)
    {
        var result = new KanjiMeaningCoverageResult
        {
            KanjiId = kanjiId,
            Kanji = kanji
        };

        if (englishMeanings is null ||
            vietnameseMeanings is null ||
            englishMeanings.Count == 0 ||
            vietnameseMeanings.Count == 0)
        {
            result.NeedsReview = true;
            result.Warnings.Add(
                "English or Vietnamese meanings are missing.");

            return result;
        }

        var english = englishMeanings
            .Select(x => x?.Trim() ?? string.Empty)
            .ToList();

        var vietnamese = vietnameseMeanings
            .Select(x => x?.Trim() ?? string.Empty)
            .ToList();

        if (english.Any(string.IsNullOrWhiteSpace) ||
            vietnamese.Any(string.IsNullOrWhiteSpace))
        {
            result.NeedsReview = true;
            result.Warnings.Add(
                "One or more meanings are empty.");
        }

        // A simple heuristic for English suffix meanings.
        // It is not a full semantic translation check.
        var suffixMeanings = english
            .Where(x =>
                x.StartsWith("-", StringComparison.Ordinal) &&
                x.Length > 1)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var suffix in suffixMeanings)
        {
            var suffixText = suffix[1..];

            var hasExplicitExplanation = vietnamese.Any(x =>
                x.Contains(suffix, StringComparison.OrdinalIgnoreCase) ||
                x.Contains(
                    $"hậu tố {suffixText}",
                    StringComparison.OrdinalIgnoreCase) ||
                x.Contains(
                    $"đuôi {suffixText}",
                    StringComparison.OrdinalIgnoreCase));

            if (!hasExplicitExplanation)
            {
                result.NeedsReview = true;

                result.MissingMeaningCandidates.Add(suffix);

                result.Warnings.Add(
                    $"English suffix '{suffix}' has no explicit Vietnamese explanation.");
            }
        }

        return result;
    }
}
