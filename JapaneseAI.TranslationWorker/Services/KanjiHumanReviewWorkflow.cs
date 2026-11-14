
using JapaneseAI.DAL.Entities;
using JapaneseAI.TranslationWorker.Models;

namespace JapaneseAI.TranslationWorker.Services;

public sealed class KanjiHumanReviewWorkflowResult
{
    public int KanjiId { get; init; }

    public string Decision { get; init; } = string.Empty;

    public string Status { get; init; } = string.Empty;

    public bool IsAccepted { get; init; }

    public bool DatabaseWritten { get; init; } = false;

    public List<string> Errors { get; init; } = new();
}

public static class KanjiHumanReviewWorkflow
{
    public static KanjiHumanReviewWorkflowResult Evaluate(
        KanjiHumanReviewDecision? decision,
        KanjiBatchReviewReportItem? reportItem,
        AITranslationRecord? audit,
        IReadOnlyList<string>? currentEnglish,
        IReadOnlyList<string>? currentVietnamese)
    {
        // Fail closed: no decision or report.
        if (decision is null || reportItem is null)
        {
            return Reject(
                decision,
                "Human review decision or report is missing.");
        }

        // Step 1: Preview.
        var report = new KanjiBatchReviewReport
        {
            DryRun = true,
            Items = new List<KanjiBatchReviewReportItem>
            {
                reportItem
            }
        };

        var previews = KanjiHumanReviewPreviewBuilder.Build(report);

        if (previews.Count != 1 ||
            !previews[0].CanProceedToDatabaseVerification)
        {
            var errors = previews.Count == 1
                ? previews[0].Warnings
                : new List<string>
                {
                    "Human review preview is unavailable."
                };

            return Reject(decision, errors);
        }

        // Step 2: Validation.
        var validationErrors =
            KanjiHumanReviewSafetyValidator.Validate(
                decision,
                reportItem,
                audit,
                currentEnglish,
                currentVietnamese);

        if (validationErrors.Count > 0)
        {
            return Reject(decision, validationErrors);
        }

        // Step 3: Dry-run only.
        var dryRun = KanjiHumanReviewDryRunService.Evaluate(
            decision,
            reportItem,
            audit,
            currentEnglish,
            currentVietnamese);

        if (!dryRun.IsAccepted)
        {
            return Reject(decision, dryRun.Errors);
        }

        // No database writes, no human approval persistence.
        return new KanjiHumanReviewWorkflowResult
        {
            KanjiId = decision.KanjiId,
            Decision = decision.Decision,
            Status = "DryRunAccepted",
            IsAccepted = true,
            DatabaseWritten = false
        };
    }

    private static KanjiHumanReviewWorkflowResult Reject(
        KanjiHumanReviewDecision? decision,
        string error)
    {
        return Reject(decision, new List<string> { error });
    }

    private static KanjiHumanReviewWorkflowResult Reject(
        KanjiHumanReviewDecision? decision,
        IEnumerable<string> errors)
    {
        return new KanjiHumanReviewWorkflowResult
        {
            KanjiId = decision?.KanjiId ?? 0,
            Decision = decision?.Decision ?? string.Empty,
            Status = "DryRunRejected",
            IsAccepted = false,
            DatabaseWritten = false,
            Errors = errors.ToList()
        };
    }
}
