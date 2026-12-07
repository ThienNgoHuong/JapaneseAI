
using JapaneseAI.DAL.Entities;
using JapaneseAI.TranslationWorker.Models;
using JapaneseAI.TranslationWorker.Services;
using Xunit;

namespace JapaneseAI.TranslationWorker.Tests;

[Trait("Category","Unit")]
public sealed class KanjiHumanReviewAuditTests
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
            "châu Á",
            "hạng nhì",
            "đứng sau",
            "hậu tố -ous"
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

    private static void AssertValid(AITranslationRecord? audit)
    {
        Assert.Empty(
            KanjiHumanReviewAuditValidator.Validate(
                CreateDecision(),
                CreateReport(),
                audit));
    }

    private static void AssertInvalid(AITranslationRecord? audit)
    {
        Assert.NotEmpty(
            KanjiHumanReviewAuditValidator.Validate(
                CreateDecision(),
                CreateReport(),
                audit));
    }

    [Fact]
    public void MatchingSyntheticAudit_IsAcceptedByCurrentValidator()
    {
        // Chỉ kiểm tra validator hiện tại.
        // Không chứng minh Gemini đã thực sự review.
        AssertValid(CreateAudit());
    }

    [Fact]
    public void NotReviewed_IsBlocked()
    {
        var audit = CreateAudit();
        audit.AIQualityStatus = "NotReviewed";

        AssertInvalid(audit);
    }

    [Fact]
    public void PendingTranslation_IsBlocked()
    {
        var audit = CreateAudit();
        audit.Status = "Pending";

        AssertInvalid(audit);
    }

    [Fact]
    public void AlreadyHumanReviewed_IsBlocked()
    {
        var audit = CreateAudit();
        audit.ReviewStatus = "Approved";

        AssertInvalid(audit);
    }

    [Fact]
    public void WrongAuditHash_IsBlocked()
    {
        var audit = CreateAudit();
        audit.AIReviewSourceHash = new string('a', 64);

        AssertInvalid(audit);
    }

    [Fact]
    public void WrongEntity_IsBlocked()
    {
        var audit = CreateAudit();
        audit.EntityId = 6;

        AssertInvalid(audit);
    }

    [Fact]
    public void MissingAudit_IsBlocked()
    {
        AssertInvalid(null);
    }
}
