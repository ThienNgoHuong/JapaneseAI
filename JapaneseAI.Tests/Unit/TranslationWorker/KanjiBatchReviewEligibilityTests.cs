using JapaneseAI.TranslationWorker.Models;
using JapaneseAI.TranslationWorker.Services;
using Xunit;

namespace JapaneseAI.TranslationWorker.Tests;

[Trait("Category","Unit")]
public sealed class KanjiBatchReviewEligibilityTests
{
    private static KanjiQualityReviewRecord CreateApproved(
        int id,
        string kanji,
        List<string> english,
        List<string> vietnamese)
    {
        return new KanjiQualityReviewRecord
        {
            KanjiId = id,
            Kanji = kanji,
            EnglishMeanings = english,
            VietnameseMeanings = vietnamese,
            AIQualityStatus = "Approved",
            IsAIApproved = true,
            ReviewReason = "Synthetic test result."
        };
    }

    [Fact]
    public void KanjiA_MissingSuffix_IsNotEligible()
    {
        var review = CreateApproved(
            1, "亜",
            new() { "Asia", "rank next", "come after", "-ous" },
            new() { "châu Á", "hạng nhì", "đứng sau" });

        var eligible =
            KanjiBatchReviewEligibilityPolicy.ApplyAndCanPass(review);

        Assert.False(eligible);
        Assert.Equal("NeedsReview", review.AIQualityStatus);
        Assert.False(review.IsAIApproved);
        Assert.Contains(review.QualityWarnings,
            x => x.Contains("-ous"));
    }

    [Fact]
    public void KanjiAi_CompleteMeanings_IsEligible()
    {
        var review = CreateApproved(
            6, "愛",
            new() { "love", "affection", "favourite" },
            new() { "yêu", "tình yêu", "tình cảm", "ưa thích" });

        Assert.True(
            KanjiBatchReviewEligibilityPolicy.ApplyAndCanPass(review));

        Assert.Equal("Approved", review.AIQualityStatus);
        Assert.Empty(review.QualityWarnings);
    }

    [Fact]
    public void ExistingQualityWarning_BlocksEligibility()
    {
        var review = CreateApproved(
            6, "愛",
            new() { "love" },
            new() { "yêu" });

        review.QualityWarnings.Add(
            "Requires manual verification.");

        Assert.False(
            KanjiBatchReviewEligibilityPolicy.ApplyAndCanPass(review));
    }

    [Fact]
    public void ReviewError_BlocksEligibility()
    {
        var review = CreateApproved(
            6, "愛",
            new() { "love" },
            new() { "yêu" });

        review.AIQualityStatus = "ReviewError";
        review.IsAIApproved = false;
        review.ReviewError = "Synthetic Gemini error.";

        Assert.False(
            KanjiBatchReviewEligibilityPolicy.ApplyAndCanPass(review));
    }
}
