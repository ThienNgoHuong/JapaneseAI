
using JapaneseAI.DAL.Entities;
using JapaneseAI.BLL.Translation.Models;

namespace JapaneseAI.BLL.Translation.Services;

public static class KanjiHumanReviewAuditValidator
{
    public static List<string> Validate(
        KanjiHumanReviewDecision? decision,
        KanjiBatchReviewReportItem? reportItem,
        AITranslationRecord? audit)
    {
        var errors = KanjiHumanReviewSourceValidator.Validate(
            decision,
            reportItem);

        if (errors.Count > 0)
            return errors;

        if (decision is null || reportItem is null)
            return ["Human review source is missing."];

        if (audit is null)
        {
            errors.Add("Audit record is missing.");
            return errors;
        }

        if (audit.EntityType != "Kanji" ||
            audit.EntityId != decision!.KanjiId ||
            audit.TargetLanguage != "vie")
        {
            errors.Add("Audit identity does not match.");
        }

        if (audit.Status != "Completed")
        {
            errors.Add("Translation audit is not completed.");
        }

        if (audit.ReviewStatus != "PendingReview")
        {
            errors.Add("Audit is not pending human review.");
        }

        if (audit.AIQualityStatus is not
            ("Approved" or "NeedsReview"))
        {
            errors.Add(
                "Audit has no persisted eligible AI review.");
        }

        if (!string.Equals(
                audit.AIQualityStatus,
                reportItem!.AIQualityStatus,
                StringComparison.Ordinal))
        {
            errors.Add(
                "Audit AI quality status differs from report.");
        }

        if (!string.Equals(
                audit.AIReviewSourceHash,
                decision.SourceHash,
                StringComparison.Ordinal))
        {
            errors.Add(
                "Audit AI review source hash does not match.");
        }

        if (string.IsNullOrWhiteSpace(audit.AIReviewJson) ||
            audit.AIReviewedAt is null)
        {
            errors.Add(
                "Persisted AI review evidence is incomplete.");
        }


        if (string.IsNullOrWhiteSpace(audit.TranslationJson))
        {
            errors.Add("Audit translation JSON is missing.");
        }
        else
        {
            try
            {
                var auditMeanings =
                    System.Text.Json.JsonSerializer.Deserialize<List<string>>(
                        audit.TranslationJson);

                if (auditMeanings is null ||
                    auditMeanings.Count == 0 ||
                    auditMeanings.Any(string.IsNullOrWhiteSpace))
                {
                    errors.Add(
                        "Audit translation meanings are invalid.");
                }
                else
                {
                    var normalizedAudit = auditMeanings
                        .Select(x => x.Trim().Normalize(
                            System.Text.NormalizationForm.FormC))
                        .ToList();

                    var normalizedReport = reportItem!.VietnameseMeanings
                        .Select(x => x.Trim().Normalize(
                            System.Text.NormalizationForm.FormC))
                        .ToList();

                    if (!normalizedAudit.SequenceEqual(
                            normalizedReport,
                            StringComparer.Ordinal))
                    {
                        errors.Add(
                            "Audit translation meanings differ from report.");
                    }
                }
            }
            catch (System.Text.Json.JsonException)
            {
                errors.Add("Audit translation JSON is invalid.");
            }
        }

        return errors;

    }
}
