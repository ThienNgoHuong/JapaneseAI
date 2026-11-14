using JapaneseAI.TranslationWorker.Models;

namespace JapaneseAI.TranslationWorker.Services;

public static class KanjiReviewSourceFreshnessValidator
{
    public static List<string> Validate(
        KanjiQualityReviewRecord? review,
        string? currentKanji,
        IReadOnlyList<string>? currentEnglish,
        IReadOnlyList<string>? currentVietnamese)
    {
        var errors = new List<string>();

        if (review is null ||
            review.KanjiId <= 0 ||
            string.IsNullOrWhiteSpace(review.Kanji) ||
            review.EnglishMeanings is null ||
            review.VietnameseMeanings is null ||
            review.EnglishMeanings.Count == 0 ||
            review.VietnameseMeanings.Count == 0 ||
            review.EnglishMeanings.Any(string.IsNullOrWhiteSpace) ||
            review.VietnameseMeanings.Any(string.IsNullOrWhiteSpace))
        {
            errors.Add("Invalid reviewed source.");
            return errors;
        }

        if (string.IsNullOrWhiteSpace(currentKanji) ||
            currentEnglish is null ||
            currentVietnamese is null ||
            currentEnglish.Count == 0 ||
            currentVietnamese.Count == 0 ||
            currentEnglish.Any(string.IsNullOrWhiteSpace) ||
            currentVietnamese.Any(string.IsNullOrWhiteSpace))
        {
            errors.Add("Current database source is missing or invalid.");
            return errors;
        }

        try
        {
            var reviewedHash = KanjiReviewHashHelper.Compute(
                review.Kanji,
                review.EnglishMeanings.ToList(),
                review.VietnameseMeanings.ToList());

            var currentHash = KanjiReviewHashHelper.Compute(
                currentKanji,
                currentEnglish.ToList(),
                currentVietnamese.ToList());

            if (!string.Equals(
                reviewedHash,
                currentHash,
                StringComparison.Ordinal))
            {
                errors.Add(
                    "Review source hash differs from current database source.");
            }
        }
        catch (ArgumentException)
        {
            errors.Add("Unable to calculate source hash.");
        }

        return errors;
    }
}
