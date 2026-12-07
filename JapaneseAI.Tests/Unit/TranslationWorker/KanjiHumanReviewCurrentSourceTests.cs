
using JapaneseAI.TranslationWorker.Models;
using JapaneseAI.TranslationWorker.Services;
using Xunit;

namespace JapaneseAI.TranslationWorker.Tests;

[Trait("Category","Unit")]
public sealed class KanjiHumanReviewCurrentSourceTests
{
    private static readonly List<string> English = new()
    {
        "Asia", "rank next", "come after", "-ous"
    };

    private static readonly List<string> Vietnamese = new()
    {
        "châu Á", "hạng nhì", "đứng sau"
    };

    private static string SourceHash =>
        KanjiReviewHashHelper.Compute(
            "亜", English, Vietnamese);

    private static KanjiHumanReviewDecision CreateDecision() => new()
    {
        KanjiId = 1,
        Kanji = "亜",
        Decision = "NeedsCorrection",
        ReviewerNote = "Thiếu giải thích hậu tố -ous.",
        CorrectedMeanings = new List<string>
        {
            "châu Á", "hạng nhì", "đứng sau", "hậu tố -ous"
        },
        SourceHash = SourceHash,
        DecidedAtUtc = DateTime.UtcNow
    };

    private static KanjiBatchReviewReportItem CreateReport() => new()
    {
        KanjiId = 1,
        Kanji = "亜",
        EnglishMeanings = English.ToList(),
        VietnameseMeanings = Vietnamese.ToList(),
        AIQualityStatus = "NeedsReview",
        IsAIApproved = false,
        SourceHash = SourceHash,
        AuditMatched = true,
        SaverDryRunAccepted = true,
        TransactionCheckPassed = true
    };

    private static void AssertSource(
        IReadOnlyList<string>? currentEnglish,
        IReadOnlyList<string>? currentVietnamese,
        bool expectedValid)
    {
        var errors = KanjiHumanReviewCurrentSourceValidator.Validate(
            CreateDecision(),
            CreateReport(),
            currentEnglish,
            currentVietnamese);

        Assert.Equal(expectedValid, errors.Count == 0);
    }

    [Fact]
    public void MatchingCurrentSource_IsAccepted()
    {
        AssertSource(English.ToList(), Vietnamese.ToList(), true);
    }

    [Fact]
    public void ChangedEnglish_IsDetected()
    {
        AssertSource(
            new List<string>
            {
                "Asia", "rank next", "changed meaning", "-ous"
            },
            Vietnamese.ToList(),
            false);
    }

    [Fact]
    public void ChangedVietnamese_IsDetected()
    {
        AssertSource(
            English.ToList(),
            new List<string>
            {
                "châu Á", "nghĩa khác", "đứng sau"
            },
            false);
    }

    [Fact]
    public void ChangedOrder_IsDetected()
    {
        AssertSource(
            English.ToList(),
            new List<string>
            {
                "hạng nhì", "châu Á", "đứng sau"
            },
            false);
    }

    [Fact]
    public void MissingEnglish_IsBlocked()
    {
        AssertSource(
            new List<string>(),
            Vietnamese.ToList(),
            false);
    }

    [Fact]
    public void MissingVietnamese_IsBlocked()
    {
        AssertSource(
            English.ToList(),
            new List<string>(),
            false);
    }

    [Fact]
    public void BlankMeaning_IsBlocked()
    {
        AssertSource(
            English.ToList(),
            new List<string>
            {
                "châu Á", " ", "đứng sau"
            },
            false);
    }
}
