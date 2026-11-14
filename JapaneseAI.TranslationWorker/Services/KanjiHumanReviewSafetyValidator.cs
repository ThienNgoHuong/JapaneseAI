
using JapaneseAI.DAL.Entities;
using JapaneseAI.TranslationWorker.Models;

namespace JapaneseAI.TranslationWorker.Services;

public static class KanjiHumanReviewSafetyValidator
{
    public static List<string> Validate(
        KanjiHumanReviewDecision? decision,
        KanjiBatchReviewReportItem? reportItem,
        AITranslationRecord? audit,
        IReadOnlyList<string>? currentEnglish,
        IReadOnlyList<string>? currentVietnamese)
    {
        var errors = KanjiHumanReviewAuditValidator.Validate(
            decision,
            reportItem,
            audit);

        if (errors.Count > 0)
        {
            return errors;
        }

        var currentSourceErrors =
            KanjiHumanReviewCurrentSourceValidator.Validate(
                decision,
                reportItem,
                currentEnglish,
                currentVietnamese);

        errors.AddRange(currentSourceErrors);

        return errors;
    }
}
