using JapaneseAI.TranslationWorker.Models;
using JapaneseAI.TranslationWorker.Services;
using Xunit;

namespace JapaneseAI.TranslationWorker.Tests;
[Trait("Category", "Unit")]
public sealed class KanjiReviewCoveragePolicyTests
{
    private static KanjiQualityReviewRecord CreateA() => new()
    {
        KanjiId = 1,
        Kanji = "亜",
        EnglishMeanings = new()
        {
            "Asia",
            "rank next",
            "come after",
            "-ous"
        },
        VietnameseMeanings = new()
        {
            "châu Á",
            "hạng nhì",
            "đứng sau"
        },
        AIQualityStatus = "Approved",
        IsAIApproved = true,
        ReviewReason = "Gemini approved."
    };
    [Fact]
    public void MissingSuffix_DowngradesApproval()
    {
        var review = CreateA();
        KanjiReviewCoveragePolicy.Apply(review);
        Assert.Equal("NeedsReview", review.AIQualityStatus);
        Assert.False(review.IsAIApproved);
        Assert.Contains(review.QualityWarnings, warning => warning.Contains("-ous"));
    }

    [Fact]
    public void CompleteMeaning_RemainsApproved()
    {
        var review = new KanjiQualityReviewRecord
        {
            KanjiId = 6,
            Kanji = "愛",
            EnglishMeanings = new()
            {
                "love",
                "affection",
                "favourite"
            },
            VietnameseMeanings = new()
            {
                "yêu",
                "tình yêu",
                "tình cảm",
                "ưa thích"
            },
            AIQualityStatus = "Approved",
            IsAIApproved = true,
            ReviewReason = "Gemini approved."
        };
        KanjiReviewCoveragePolicy.Apply(review);
        Assert.Equal("Approved", review.AIQualityStatus);
        Assert.True(review.IsAIApproved);
        Assert.Empty(review.QualityWarnings);
    }

    [Fact]
    public void ReviewError_RemainsUnchanged()
    {
        var review = new KanjiQualityReviewRecord
        {
            KanjiId = 1,
            Kanji = "亜",
            EnglishMeanings = new()
            {
                "Asia",
                "-ous"
            },
            VietnameseMeanings = new()
            {
                "châu Á"
            },
            AIQualityStatus = "ReviewError",
            IsAIApproved = false,
            ReviewError = "Simulated failure."
        };
        KanjiReviewCoveragePolicy.Apply(review);
        Assert.Equal("ReviewError", review.AIQualityStatus);
        Assert.False(review.IsAIApproved);
        Assert.Empty(review.QualityWarnings);
    }

    [Fact]
    public void ApplyingTwice_DoesNotDuplicateWarnings()
    {
        var review = CreateA();
        KanjiReviewCoveragePolicy.Apply(review);
        KanjiReviewCoveragePolicy.Apply(review);
        Assert.Single(review.QualityWarnings);
    }
}
