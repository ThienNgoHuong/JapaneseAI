
using JapaneseAI.TranslationWorker.Models;

namespace JapaneseAI.TranslationWorker.Services;

public static class KanjiBatchReviewReportValidator
{
    private static readonly HashSet<string> ValidStatuses = new(
        StringComparer.Ordinal)
    {
        "Approved",
        "NeedsReview",
        "ReviewError",
        "Skipped"
    };

    public static KanjiBatchReviewValidationResult Validate(
        KanjiBatchReviewReport? report)
    {
        var result = new KanjiBatchReviewValidationResult();

        if (report is null)
        {
            result.Errors.Add("Report is null.");
            return result;
        }

        if (!report.DryRun)
        {
            result.Errors.Add(
                "Only DRY-RUN reports are accepted.");
        }

        if (report.Items is null)
        {
            result.Errors.Add("Report items are null.");
            return result;
        }

        result.TotalItems = report.Items.Count;

        var seenIds = new HashSet<int>();

        foreach (var item in report.Items)
        {
            if (item is null)
            {
                result.Errors.Add("Report contains a null item.");
                continue;
            }

            var prefix = $"Kanji {item.KanjiId}";

            if (item.KanjiId <= 0)
            {
                result.Errors.Add(
                    $"{prefix}: Invalid Kanji ID.");
            }

            if (!seenIds.Add(item.KanjiId))
            {
                result.Errors.Add(
                    $"{prefix}: Duplicate Kanji ID.");
            }

            if (!ValidStatuses.Contains(item.AIQualityStatus))
            {
                result.Errors.Add(
                    $"{prefix}: Invalid AI quality status.");
                continue;
            }

            switch (item.AIQualityStatus)
            {
                case "Approved":
                    result.ApprovedCount++;
                    break;

                case "NeedsReview":
                    result.NeedsReviewCount++;
                    break;

                case "ReviewError":
                    result.ReviewErrorCount++;
                    break;

                case "Skipped":
                    result.SkippedCount++;
                    break;
            }

            if (item.AIQualityStatus == "Skipped")
            {
                if (item.IsAIApproved ||
                    item.AuditMatched ||
                    item.SaverDryRunAccepted ||
                    item.TransactionCheckPassed ||
                    !string.IsNullOrEmpty(item.SourceHash))
                {
                    result.Errors.Add(
                        $"{prefix}: Unsafe Skipped item.");
                }

                if (string.IsNullOrWhiteSpace(item.ReviewReason))
                {
                    result.Errors.Add(
                        $"{prefix}: Missing skip reason.");
                }

                continue;
            }

            if (string.IsNullOrWhiteSpace(item.Kanji) ||
                item.EnglishMeanings is null ||
                item.VietnameseMeanings is null ||
                item.EnglishMeanings.Count == 0 ||
                item.VietnameseMeanings.Count == 0)
            {
                result.Errors.Add(
                    $"{prefix}: Missing source data.");
                continue;
            }


            if (string.IsNullOrWhiteSpace(item.SourceHash) ||
                item.SourceHash.Length != 64 ||
                !item.SourceHash.All(Uri.IsHexDigit))
            {
                result.Errors.Add(
                    $"{prefix}: Invalid SourceHash format.");
            }
            else
            {
                var sourceRecord = new KanjiQualityReviewRecord
                {
                    KanjiId = item.KanjiId,
                    Kanji = item.Kanji,
                    EnglishMeanings = item.EnglishMeanings.ToList(),
                    VietnameseMeanings = item.VietnameseMeanings.ToList(),

                    // Use a valid review state only to calculate
                    // the source hash through the existing builder.
                    AIQualityStatus = "ReviewError",
                    IsAIApproved = false,
                    ReviewError = "Source hash validation."
                };

                try
                {
                    var expectedHash =
                        KanjiQualityReviewPayloadBuilder
                            .Build(sourceRecord)
                            .SourceHash;

                    if (!string.Equals(
                        item.SourceHash,
                        expectedHash,
                        StringComparison.Ordinal))
                    {
                        result.Errors.Add(
                            $"{prefix}: SourceHash mismatch.");
                    }
                }
                catch (Exception ex)
                {
                    result.Errors.Add(
                        $"{prefix}: Cannot calculate SourceHash: {ex.Message}");
                }
            }


            if (item.AIQualityStatus == "ReviewError")
            {
                if (item.IsAIApproved ||
                    item.AuditMatched ||
                    item.SaverDryRunAccepted ||
                    item.TransactionCheckPassed)
                {
                    result.Errors.Add(
                        $"{prefix}: Unsafe ReviewError item.");
                }

                if (string.IsNullOrWhiteSpace(item.ReviewError))
                {
                    result.Errors.Add(
                        $"{prefix}: Missing review error.");
                }
            }
            else
            {
                if (item.AIQualityStatus == "Approved" &&
                    !item.IsAIApproved)
                {
                    result.Errors.Add(
                        $"{prefix}: Approved status mismatch.");
                }

                if (item.AIQualityStatus == "NeedsReview" &&
                    item.IsAIApproved)
                {
                    result.Errors.Add(
                        $"{prefix}: NeedsReview status mismatch.");
                }

                if (!item.AuditMatched ||
                    !item.SaverDryRunAccepted ||
                    !item.TransactionCheckPassed)
                {
                    result.Warnings.Add(
                        $"{prefix}: Review checks are incomplete.");
                }
            }
        }

        result.IsValid = result.Errors.Count == 0;

        return result;
    }
}
