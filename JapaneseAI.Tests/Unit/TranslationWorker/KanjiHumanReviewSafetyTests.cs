
using JapaneseAI.DAL.Entities;
using JapaneseAI.TranslationWorker.Models;
using JapaneseAI.TranslationWorker.Services;
using Xunit;

namespace JapaneseAI.TranslationWorker.Tests;

[Trait("Category","Unit")]
public sealed class KanjiHumanReviewSafetyTests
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

    private static AITranslationRecord CreateAudit() => new()
    {
        Id = 2,
        EntityType = "Kanji",
        EntityId = 1,
        TargetLanguage = "vie",
        Status = "Completed",
        ReviewStatus = "PendingReview",
        AIQualityStatus = "NeedsReview",
        AIReviewSourceHash = SourceHash,
        AIReviewJson = "{\"test\":true}",
        AIReviewedAt = DateTime.UtcNow,
        TranslationJson = "[\"châu Á\",\"hạng nhì\",\"đứng sau\"]"
    };

    private static void AssertSafety(
        AITranslationRecord audit,
        IReadOnlyList<string> currentEnglish,
        IReadOnlyList<string> currentVietnamese,
        bool expectedValid)
    {
        var errors = KanjiHumanReviewSafetyValidator.Validate(
            CreateDecision(),
            CreateReport(),
            audit,
            currentEnglish,
            currentVietnamese);

        Assert.Equal(expectedValid, errors.Count == 0);
    }

    [Fact]
    public void MatchingSyntheticAudit_IsAcceptedByCurrentValidator()
    {
        // Test validator hiện tại, không xác thực nguồn Gemini.
        AssertSafety(
            CreateAudit(),
            English.ToList(),
            Vietnamese.ToList(),
            true);
    }

    [Fact]
    public void NotReviewed_IsBlocked()
    {
        var audit = CreateAudit();
        audit.AIQualityStatus = "NotReviewed";

        AssertSafety(audit, English.ToList(), Vietnamese.ToList(), false);
    }

    [Fact]
    public void ChangedCurrentEnglish_IsBlocked()
    {
        AssertSafety(
            CreateAudit(),
            new List<string>
            {
                "Asia", "rank next", "changed meaning", "-ous"
            },
            Vietnamese.ToList(),
            false);
    }

    [Fact]
    public void ChangedCurrentVietnamese_IsBlocked()
    {
        AssertSafety(
            CreateAudit(),
            English.ToList(),
            new List<string>
            {
                "châu Á", "nghĩa khác", "đứng sau"
            },
            false);
    }

    [Fact]
    public void ChangedAuditTranslation_IsBlocked()
    {
        var audit = CreateAudit();
        audit.TranslationJson =
            "[\"châu Á\",\"nghĩa khác\",\"đứng sau\"]";

        AssertSafety(audit, English.ToList(), Vietnamese.ToList(), false);
    }

    [Fact]
    public void WrongAuditHash_IsBlocked()
    {
        var audit = CreateAudit();
        audit.AIReviewSourceHash = new string('a', 64);

        AssertSafety(audit, English.ToList(), Vietnamese.ToList(), false);
    }

    [Fact]
    public void AlreadyHumanReviewed_IsBlocked()
    {
        var audit = CreateAudit();
        audit.ReviewStatus = "Approved";

        AssertSafety(audit, English.ToList(), Vietnamese.ToList(), false);
    }
}
