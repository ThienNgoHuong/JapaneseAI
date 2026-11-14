using JapaneseAI.TranslationWorker.Models;

namespace JapaneseAI.TranslationWorker.Services;

public static class KanjiBatchReviewEligibilityPolicy
{
    // Checks translation quality eligibility only.
    // Does not verify Gemini identity or authorize database writes.
    public static bool ApplyAndCanPass(
        KanjiQualityReviewRecord review)
    {
        ArgumentNullException.ThrowIfNull(review);

        KanjiReviewCoveragePolicy.Apply(review);

        return review.KanjiId > 0
            && !string.IsNullOrWhiteSpace(review.Kanji)
            && review.AIQualityStatus == "Approved"
            && review.IsAIApproved
            && string.IsNullOrWhiteSpace(review.ReviewError)
            && review.QualityWarnings is { Count: 0 };
    }
}
