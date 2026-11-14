
using JapaneseAI.TranslationWorker.Models;

namespace JapaneseAI.TranslationWorker.Services;

public static class KanjiReviewCoveragePolicy
{
    public static void Apply(KanjiQualityReviewRecord review)
    {
        ArgumentNullException.ThrowIfNull(review);

        // Do not override failed or skipped reviews.
        if (review.AIQualityStatus != "Approved" &&
            review.AIQualityStatus != "NeedsReview")
        {
            return;
        }

        var coverage = KanjiMeaningCoverageValidator.Validate(
            review.KanjiId,
            review.Kanji,
            review.EnglishMeanings,
            review.VietnameseMeanings);

        foreach (var warning in coverage.Warnings)
        {
            if (!review.QualityWarnings.Contains(warning))
            {
                review.QualityWarnings.Add(warning);
            }
        }

        if (coverage.NeedsReview)
        {
            review.AIQualityStatus = "NeedsReview";
            review.IsAIApproved = false;

            if (string.IsNullOrWhiteSpace(review.ReviewReason))
            {
                review.ReviewReason =
                    "Meaning coverage requires human review.";
            }
        }
    }
}
