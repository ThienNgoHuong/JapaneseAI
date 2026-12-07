using JapaneseAI.TranslationWorker.Models;
using JapaneseAI.TranslationWorker.Services;
using Xunit;

namespace JapaneseAI.TranslationWorker.Tests;

[Trait("Category","Unit")]
public sealed class KanjiReviewPayloadTests
{
    private static KanjiQualityReviewRecord CreateReview(
        string status,
        bool approved,
        bool withWarning = false,
        string? error = null)
    {
        return new KanjiQualityReviewRecord
        {
            KanjiId = 6,
            Kanji = "\u611B",
            EnglishMeanings = new()
            {
                "love", "affection", "favourite"
            },
            VietnameseMeanings = new()
            {
                "yêu", "tình yêu", "tình cảm", "ưa thích"
            },
            AIQualityStatus = status,
            IsAIApproved = approved,
            ReviewReason = "Kết quả kiểm tra thử nghiệm.",
            SuggestedMeanings = new(),
            QualityWarnings = withWarning
                ? new() { "Cần kiểm tra lại nghĩa." }
                : new(),
            ReviewError = error
        };
    }

    [Theory]
    [InlineData("Approved", true, false, null, true)]
    [InlineData("Approved", true, true, null, false)]
    [InlineData("Approved", false, false, null, false)]
    [InlineData("NeedsReview", false, false, null, true)]
    [InlineData("ReviewError", false, false, null, false)]
    [InlineData("ReviewError", false, false, "Gemini returned invalid JSON.", true)]
    [InlineData("PendingReview", false, false, null, false)]
    [InlineData("Approved", true, false, "Gemini review failed.", false)]
    [InlineData("NeedsReview", true, false, null, false)]
    [InlineData("ReviewError", true, false, "Invalid review response.", false)]
    public void PayloadValidation(
        string status,
        bool approved,
        bool withWarning,
        string? error,
        bool expectedValid)
    {
        var review = CreateReview(
            status, approved, withWarning, error);

        if (!expectedValid)
        {
            Assert.Throws<ArgumentException>(() =>
                KanjiQualityReviewPayloadBuilder.Build(review));
            return;
        }

        var payload =
            KanjiQualityReviewPayloadBuilder.Build(review);

        Assert.False(string.IsNullOrWhiteSpace(payload.ReviewJson));
        Assert.Equal(64, payload.SourceHash.Length);
        Assert.Equal(DateTimeKind.Utc, payload.ReviewedAt.Kind);
    }
}
