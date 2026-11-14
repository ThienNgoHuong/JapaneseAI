
using JapaneseAI.TranslationWorker.Models;

namespace JapaneseAI.TranslationWorker.Services;

public static class KanjiHumanReviewCurrentSourceValidator
{
    public static List<string> Validate(
        KanjiHumanReviewDecision? decision,
        KanjiBatchReviewReportItem? reportItem,
        IReadOnlyList<string>? currentEnglish,
        IReadOnlyList<string>? currentVietnamese)
    {
        var errors = KanjiHumanReviewSourceValidator.Validate(
            decision,
            reportItem);

        if (errors.Count > 0)
            return errors;

        if (currentEnglish is null ||
            currentVietnamese is null ||
            currentEnglish.Count == 0 ||
            currentVietnamese.Count == 0)
        {
            errors.Add("Current Kanji meanings are missing.");
            return errors;
        }

        if (currentEnglish.Any(string.IsNullOrWhiteSpace) ||
            currentVietnamese.Any(string.IsNullOrWhiteSpace))
        {
            errors.Add("Current Kanji meanings contain empty values.");
            return errors;
        }

        var currentHash = KanjiReviewHashHelper.Compute(
            reportItem!.Kanji,
            currentEnglish,
            currentVietnamese);

        if (!string.Equals(
                decision!.SourceHash,
                currentHash,
                StringComparison.Ordinal))
        {
            errors.Add(
                "Current Kanji meanings differ from reviewed source.");
        }

        return errors;
    }
}
