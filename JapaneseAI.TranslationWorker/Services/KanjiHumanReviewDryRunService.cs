
using JapaneseAI.DAL.Entities;
using JapaneseAI.TranslationWorker.Models;

namespace JapaneseAI.TranslationWorker.Services;

public sealed class KanjiHumanReviewDryRunResult
{
    public int KanjiId { get; init; }

    public string Decision { get; init; } = string.Empty;

    public bool IsAccepted { get; init; }

    public bool DatabaseWritten { get; init; } = false;

    public string Status { get; init; } = string.Empty;

    public List<string> Errors { get; init; } = new();
}

public static class KanjiHumanReviewDryRunService
{
    public static KanjiHumanReviewDryRunResult Evaluate(
        KanjiHumanReviewDecision? decision,
        KanjiBatchReviewReportItem? reportItem,
        AITranslationRecord? audit,
        IReadOnlyList<string>? currentEnglish,
        IReadOnlyList<string>? currentVietnamese)
    {
        var errors = KanjiHumanReviewSafetyValidator.Validate(
            decision,
            reportItem,
            audit,
            currentEnglish,
            currentVietnamese);

        return new KanjiHumanReviewDryRunResult
        {
            KanjiId = decision?.KanjiId ?? 0,
            Decision = decision?.Decision ?? string.Empty,
            IsAccepted = errors.Count == 0,
            DatabaseWritten = false,
            Status = errors.Count == 0
                ? "DryRunAccepted"
                : "DryRunRejected",
            Errors = errors
        };
    }
}
