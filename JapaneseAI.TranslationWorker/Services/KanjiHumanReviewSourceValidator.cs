
using JapaneseAI.TranslationWorker.Models;

namespace JapaneseAI.TranslationWorker.Services;

public static class KanjiHumanReviewSourceValidator
{
    public static List<string> Validate(
        KanjiHumanReviewDecision? decision,
        KanjiBatchReviewReportItem? reportItem)
    {
        var errors =
            KanjiHumanReviewDecisionValidator.Validate(decision);

        if (errors.Count > 0)
            return errors;

        if (reportItem is null)
        {
            errors.Add("AI review report item is missing.");
            return errors;
        }

        if (decision!.KanjiId != reportItem.KanjiId)
        {
            errors.Add("KanjiId does not match the report.");
        }

        if (!string.Equals(
                decision.Kanji,
                reportItem.Kanji,
                StringComparison.Ordinal))
        {
            errors.Add("Kanji does not match the report.");
        }

        if (reportItem.AIQualityStatus is not
            ("Approved" or "NeedsReview"))
        {
            errors.Add(
                "Report item is not eligible for human review.");
        }

        if (!reportItem.FromPersistedEvidence && (!reportItem.AuditMatched ||
            !reportItem.SaverDryRunAccepted ||
            !reportItem.TransactionCheckPassed))
        {
            errors.Add(
                "AI review safety checks are incomplete.");
        }

        if (!string.Equals(
                decision.SourceHash,
                reportItem.SourceHash,
                StringComparison.Ordinal))
        {
            errors.Add(
                "SourceHash does not match the report.");
        }

        if (reportItem.EnglishMeanings is null ||
            reportItem.VietnameseMeanings is null ||
            reportItem.EnglishMeanings.Count == 0 ||
            reportItem.VietnameseMeanings.Count == 0 ||
            reportItem.EnglishMeanings.Any(string.IsNullOrWhiteSpace) ||
            reportItem.VietnameseMeanings.Any(string.IsNullOrWhiteSpace))
        {
            errors.Add("Report source meanings are missing.");
            return errors;
        }

        var currentHash = KanjiReviewHashHelper.Compute(
            reportItem.Kanji,
            reportItem.EnglishMeanings,
            reportItem.VietnameseMeanings);

        if (!string.Equals(
                decision.SourceHash,
                currentHash,
                StringComparison.Ordinal))
        {
            errors.Add(
                "SourceHash does not match report content.");
        }

        return errors;
    }
}
