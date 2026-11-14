using JapaneseAI.DAL.Entities;

namespace JapaneseAI.TranslationWorker.Services;

public static class KanjiAIReviewAuditEligibilityPolicy
{
    // Policy validation only. Never authorizes a DB write.
    public static List<string> Validate(
        AITranslationRecord? audit,
        int expectedKanjiId)
    {
        var errors = new List<string>();

        if (expectedKanjiId <= 0)
        {
            errors.Add("Invalid expected KanjiId.");
        }

        if (audit is null)
        {
            errors.Add("Audit record is missing.");
            return errors;
        }

        if (audit.EntityType != "Kanji")
            errors.Add("Audit entity type mismatch.");

        if (audit.EntityId != expectedKanjiId)
            errors.Add("Audit KanjiId mismatch.");

        if (audit.TargetLanguage != "vie")
            errors.Add("Audit target language mismatch.");

        if (audit.Status != "Completed")
            errors.Add("Translation is not Completed.");

        if (audit.ReviewStatus != "PendingReview")
            errors.Add("Human review is not PendingReview.");

        if (audit.AIQualityStatus != "NotReviewed")
            errors.Add("AI quality is already processed.");

        return errors;
    }
}
