using JapaneseAI.TranslationWorker.Models;
using JapaneseAI.TranslationWorker.Services;
using Xunit;

namespace JapaneseAI.TranslationWorker.Tests;

[Trait("Category","Unit")]
public sealed class KanjiReviewSourceFreshnessTests
{
    private static KanjiQualityReviewRecord CreateReview() => new()
    {
        KanjiId = 6,
        Kanji = "愛",
        EnglishMeanings = new()
        {
            "love", "affection", "favourite"
        },
        VietnameseMeanings = new()
        {
            "yêu", "tình yêu", "tình cảm", "ưa thích"
        },
        AIQualityStatus = "Approved",
        IsAIApproved = true,
        ReviewReason = "Synthetic test."
    };

    private static List<string> Validate(
        KanjiQualityReviewRecord review,
        string kanji = "愛",
        List<string>? english = null,
        List<string>? vietnamese = null)
    {
        return KanjiReviewSourceFreshnessValidator.Validate(
            review,
            kanji,
            english ?? new()
            {
                "love", "affection", "favourite"
            },
            vietnamese ?? new()
            {
                "yêu", "tình yêu", "tình cảm", "ưa thích"
            });
    }

    [Fact]
    public void MatchingDatabaseSource_Passes()
    {
        Assert.Empty(Validate(CreateReview()));
    }

    [Fact]
    public void ModifiedEnglish_IsBlocked()
    {
        var errors = Validate(
            CreateReview(),
            english: new()
            {
                "love", "modified", "favourite"
            });

        Assert.NotEmpty(errors);
    }

    [Fact]
    public void ModifiedVietnamese_IsBlocked()
    {
        var errors = Validate(
            CreateReview(),
            vietnamese: new()
            {
                "yêu", "đã sửa", "tình cảm", "ưa thích"
            });

        Assert.NotEmpty(errors);
    }

    [Fact]
    public void ModifiedKanjiLiteral_IsBlocked()
    {
        Assert.NotEmpty(
            Validate(CreateReview(), kanji: "亜"));
    }

    [Fact]
    public void ReorderedMeanings_AreBlocked()
    {
        var meanings = new List<string>
        {
            "ưa thích", "tình cảm", "tình yêu", "yêu"
        };

        Assert.NotEmpty(
            Validate(
                CreateReview(),
                vietnamese: meanings));
    }

    [Fact]
    public void MissingDatabaseMeanings_AreBlocked()
    {
        var errors =
            KanjiReviewSourceFreshnessValidator.Validate(
                CreateReview(),
                "愛",
                Array.Empty<string>(),
                Array.Empty<string>());

        Assert.NotEmpty(errors);
    }

    [Fact]
    public void InvalidReviewInput_IsBlocked()
    {
        var review = CreateReview();
        review.EnglishMeanings.Clear();

        Assert.NotEmpty(
            Validate(review));
    }
}
