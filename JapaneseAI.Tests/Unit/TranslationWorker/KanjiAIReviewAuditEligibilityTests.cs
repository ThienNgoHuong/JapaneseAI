using JapaneseAI.DAL.Entities;
using JapaneseAI.TranslationWorker.Services;
using Xunit;

namespace JapaneseAI.TranslationWorker.Tests;

[Trait("Category","Unit")]
public sealed class KanjiAIReviewAuditEligibilityTests
{
    private static AITranslationRecord CreateAudit() => new()
    {
        Id = 1,
        EntityType = "Kanji",
        EntityId = 6,
        TargetLanguage = "vie",
        Status = "Completed",
        ReviewStatus = "PendingReview",
        AIQualityStatus = "NotReviewed"
    };

    [Fact]
    public void EligibleAudit_Passes()
    {
        Assert.Empty(
            KanjiAIReviewAuditEligibilityPolicy.Validate(
                CreateAudit(), 6));
    }

    [Fact]
    public void IncompleteTranslation_IsBlocked()
    {
        var audit = CreateAudit();
        audit.Status = "Pending";

        Assert.NotEmpty(
            KanjiAIReviewAuditEligibilityPolicy.Validate(audit, 6));
    }

    [Fact]
    public void AlreadyAIReviewed_IsBlockedEvenWhenCompleted()
    {
        var audit = CreateAudit();
        audit.AIQualityStatus = "Approved";

        Assert.Contains(
            KanjiAIReviewAuditEligibilityPolicy.Validate(audit, 6),
            e => e.Contains("AI quality"));
    }

    [Fact]
    public void AlreadyHumanApproved_IsBlockedEvenWhenCompleted()
    {
        var audit = CreateAudit();
        audit.ReviewStatus = "Approved";

        Assert.Contains(
            KanjiAIReviewAuditEligibilityPolicy.Validate(audit, 6),
            e => e.Contains("Human review"));
    }

    [Fact]
    public void WrongEntityType_IsBlocked()
    {
        var audit = CreateAudit();
        audit.EntityType = "Vocabulary";

        Assert.NotEmpty(
            KanjiAIReviewAuditEligibilityPolicy.Validate(audit, 6));
    }

    [Fact]
    public void WrongKanjiId_IsBlocked()
    {
        Assert.NotEmpty(
            KanjiAIReviewAuditEligibilityPolicy.Validate(
                CreateAudit(), 1));
    }

    [Fact]
    public void WrongLanguage_IsBlocked()
    {
        var audit = CreateAudit();
        audit.TargetLanguage = "eng";

        Assert.NotEmpty(
            KanjiAIReviewAuditEligibilityPolicy.Validate(audit, 6));
    }

    [Fact]
    public void MissingAudit_IsBlocked()
    {
        Assert.NotEmpty(
            KanjiAIReviewAuditEligibilityPolicy.Validate(null, 6));
    }
}
