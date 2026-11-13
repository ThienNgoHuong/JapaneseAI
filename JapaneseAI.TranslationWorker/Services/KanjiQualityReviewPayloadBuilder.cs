
using System.Text.Json;
using JapaneseAI.TranslationWorker.Models;

namespace JapaneseAI.TranslationWorker.Services;

public static class KanjiQualityReviewPayloadBuilder
{
    public static (
        string Status,
        string ReviewJson,
        DateTime ReviewedAt,
        string SourceHash
    ) Build(KanjiQualityReviewRecord review)
    {
        ArgumentNullException.ThrowIfNull(review);

        if (review.KanjiId <= 0 ||
            string.IsNullOrWhiteSpace(review.Kanji) ||
            review.EnglishMeanings is null ||
            review.EnglishMeanings.Count == 0 ||
            review.EnglishMeanings.Any(string.IsNullOrWhiteSpace) ||
            review.VietnameseMeanings is null ||
            review.VietnameseMeanings.Count == 0 ||
            review.VietnameseMeanings.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException(
                "Invalid Kanji quality review input.",
                nameof(review));
        }

        var status = review.AIQualityStatus;

        if (status != "Approved" &&
            status != "NeedsReview" &&
            status != "ReviewError")
        {
            throw new ArgumentException(
                $"Unsupported AI quality status: {status}",
                nameof(review));
        }


        if (review.QualityWarnings is null ||
            review.SuggestedMeanings is null)
        {
            throw new ArgumentException(
                "Review warnings and suggestions must not be null.",
                nameof(review));
        }

        var hasWarnings = review.QualityWarnings.Count > 0;
        var hasError = !string.IsNullOrWhiteSpace(review.ReviewError);

        if (status == "Approved")
        {
            if (!review.IsAIApproved ||
                hasWarnings ||
                hasError)
            {
                throw new ArgumentException(
                    "Approved review must be AI-approved, " +
                    "without warnings or errors.",
                    nameof(review));
            }
        }

        if (status == "NeedsReview")
        {
            if (review.IsAIApproved &&
                !hasWarnings &&
                !hasError)
            {
                throw new ArgumentException(
                    "NeedsReview requires AI rejection, " +
                    "quality warnings, or a review error.",
                    nameof(review));
            }
        }

        if (status == "ReviewError")
        {
            if (review.IsAIApproved ||
                !hasError)
            {
                throw new ArgumentException(
                    "ReviewError requires an error message " +
                    "and must not be AI-approved.",
                    nameof(review));
            }
        }


        var payload = new
        {
            review.KanjiId,
            review.Kanji,
            review.EnglishMeanings,
            review.VietnameseMeanings,
            review.IsAIApproved,
            review.ReviewReason,
            review.SuggestedMeanings,
            review.QualityWarnings,
            review.ReviewError
        };

        var reviewJson = JsonSerializer.Serialize(payload);

        var sourceHash = KanjiReviewHashHelper.Compute(
            review.Kanji,
            review.EnglishMeanings,
            review.VietnameseMeanings);

        return (
            Status: status,
            ReviewJson: reviewJson,
            ReviewedAt: DateTime.UtcNow,
            SourceHash: sourceHash
        );
    }
}
