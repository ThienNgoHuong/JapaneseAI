
using JapaneseAI.TranslationWorker.Models;

namespace JapaneseAI.TranslationWorker.Services;

public sealed class KanjiHumanReviewPreviewItem
{
    public int KanjiId { get; init; }

    public string Kanji { get; init; } = string.Empty;

    public List<string> EnglishMeanings { get; init; } = new();

    public List<string> VietnameseMeanings { get; init; } = new();

    public string AIQualityStatus { get; init; } = string.Empty;

    public string ReviewReason { get; init; } = string.Empty;

    public List<string> SuggestedMeanings { get; init; } = new();

    public List<string> Warnings { get; init; } = new();

    public bool CanProceedToDatabaseVerification { get; init; }

    public string PreviewStatus { get; init; } = string.Empty;
}

public static class KanjiHumanReviewPreviewBuilder
{
    public static List<KanjiHumanReviewPreviewItem> Build(
        KanjiBatchReviewReport? report)
    {
        if (report?.Items is null)
            return new();

        var results = new List<KanjiHumanReviewPreviewItem>();

        foreach (var item in report.Items)
        {
            if (item is null)
                continue;

            var warnings = new List<string>();

            if (item.KanjiId <= 0 ||
                string.IsNullOrWhiteSpace(item.Kanji))
            {
                warnings.Add("Invalid Kanji identity.");
            }

            if (item.EnglishMeanings is null ||
                item.VietnameseMeanings is null ||
                item.EnglishMeanings.Count == 0 ||
                item.VietnameseMeanings.Count == 0 ||
                item.EnglishMeanings.Any(string.IsNullOrWhiteSpace) ||
                item.VietnameseMeanings.Any(string.IsNullOrWhiteSpace))
            {
                warnings.Add("Source meanings are missing or invalid.");
            }

            if (item.AIQualityStatus is not
                ("Approved" or "NeedsReview"))
            {
                warnings.Add(
                    "AI review status is not eligible for human review.");
            }

            if (!item.FromPersistedEvidence && (!item.AuditMatched ||
                !item.SaverDryRunAccepted ||
                !item.TransactionCheckPassed))
            {
                warnings.Add("AI review safety checks are incomplete.");
            }

            if (string.IsNullOrWhiteSpace(item.SourceHash) ||
                item.SourceHash.Length != 64 ||
                !item.SourceHash.All(
                    c => c is >= '0' and <= '9'
                        or >= 'a' and <= 'f'))
            {
                warnings.Add("SourceHash is invalid.");
            }
            else if (item.EnglishMeanings is { Count: > 0 } &&
                     item.VietnameseMeanings is { Count: > 0 } &&
                     !item.EnglishMeanings.Any(string.IsNullOrWhiteSpace) &&
                     !item.VietnameseMeanings.Any(string.IsNullOrWhiteSpace) &&
                     !string.IsNullOrWhiteSpace(item.Kanji))
            {
                var computedHash = KanjiReviewHashHelper.Compute(
                    item.Kanji,
                    item.EnglishMeanings,
                    item.VietnameseMeanings);

                if (!string.Equals(
                    computedHash,
                    item.SourceHash,
                    StringComparison.Ordinal))
                {
                    warnings.Add("SourceHash does not match report content.");
                }
            }

            if (!string.IsNullOrWhiteSpace(item.ReviewError))
            {
                warnings.Add("AI review reported an error.");
            }

            var hasBlockingErrors = warnings.Count > 0;
            if (item.QualityWarnings is not null)
            {
                warnings.AddRange(item.QualityWarnings);
            }

            var canProceed = !hasBlockingErrors && (item.FromPersistedEvidence || warnings.Count == 0);

            results.Add(new KanjiHumanReviewPreviewItem
            {
                KanjiId = item.KanjiId,
                Kanji = item.Kanji,
                EnglishMeanings = item.EnglishMeanings?.ToList() ?? new(),
                VietnameseMeanings = item.VietnameseMeanings?.ToList() ?? new(),
                AIQualityStatus = item.AIQualityStatus,
                ReviewReason = item.ReviewReason,
                SuggestedMeanings = item.SuggestedMeanings?.ToList() ?? new(),
                Warnings = warnings,
                CanProceedToDatabaseVerification = canProceed,
                PreviewStatus = canProceed
                    ? "RequiresDatabaseVerification"
                    : "BlockedByReport"
            });
        }

        return results;
    }
}
