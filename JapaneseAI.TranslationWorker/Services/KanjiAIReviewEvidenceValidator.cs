
using System.Text.Json;
using JapaneseAI.DAL.Entities;
using JapaneseAI.TranslationWorker.Models;

namespace JapaneseAI.TranslationWorker.Services;

public static class KanjiAIReviewEvidenceValidator
{
    public static List<string> Validate(
        AITranslationRecord? audit,
        KanjiBatchReviewReportItem? reportItem)
    {
        var errors = new List<string>();

        if (audit is null || reportItem is null)
        {
            errors.Add("Audit or report item is missing.");
            return errors;
        }

        if (audit.AIQualityStatus is not
            ("Approved" or "NeedsReview"))
        {
            errors.Add("Persisted AI review is not eligible.");
            return errors;
        }

        if (string.IsNullOrWhiteSpace(audit.AIReviewJson))
        {
            errors.Add("AI review JSON is missing.");
            return errors;
        }

        try
        {
            using var document =
                JsonDocument.Parse(audit.AIReviewJson);

            var root = document.RootElement;

            if (root.ValueKind != JsonValueKind.Object)
            {
                errors.Add("AI review JSON must be an object.");
                return errors;
            }

            if (!root.TryGetProperty(
                    "KanjiId", out var kanjiId) ||
                kanjiId.ValueKind != JsonValueKind.Number ||
                !kanjiId.TryGetInt32(out var id) ||
                id != reportItem.KanjiId)
            {
                errors.Add("AI review KanjiId does not match.");
            }

            if (!root.TryGetProperty(
                    "Kanji", out var kanji) ||
                kanji.ValueKind != JsonValueKind.String ||
                kanji.GetString() != reportItem.Kanji)
            {
                errors.Add("AI review Kanji does not match.");
            }

            if (!root.TryGetProperty(
                    "IsAIApproved", out var approved) ||
                approved.ValueKind is not
                    (JsonValueKind.True or JsonValueKind.False))
            {
                errors.Add("AI review approval flag is invalid.");
            }
            else
            {
                var isApproved = approved.GetBoolean();

                if (isApproved != reportItem.IsAIApproved)
                {
                    errors.Add(
                        "AI review approval differs from report.");
                }
            }


            bool CheckStringArray(
                string propertyName,
                IReadOnlyList<string>? expected)
            {
                if (!root.TryGetProperty(propertyName, out var element) ||
                    element.ValueKind != JsonValueKind.Array ||
                    expected is null)
                {
                    errors.Add($"AI review {propertyName} is invalid.");
                    return false;
                }

                var values = new List<string>();

                foreach (var value in element.EnumerateArray())
                {
                    if (value.ValueKind != JsonValueKind.String ||
                        string.IsNullOrWhiteSpace(value.GetString()))
                    {
                        errors.Add($"AI review {propertyName} contains invalid values.");
                        return false;
                    }

                    values.Add(value.GetString()!);
                }

                if (!values.SequenceEqual(expected, StringComparer.Ordinal))
                {
                    errors.Add($"AI review {propertyName} differs from report.");
                    return false;
                }

                return true;
            }

            CheckStringArray(
                "EnglishMeanings",
                reportItem.EnglishMeanings);

            CheckStringArray(
                "VietnameseMeanings",
                reportItem.VietnameseMeanings);

            CheckStringArray(
                "SuggestedMeanings",
                reportItem.SuggestedMeanings);

            CheckStringArray(
                "QualityWarnings",
                reportItem.QualityWarnings);

            if (!root.TryGetProperty("ReviewReason", out var reason) ||
                reason.ValueKind != JsonValueKind.String ||
                reason.GetString() != reportItem.ReviewReason)
            {
                errors.Add("AI review reason differs from report.");
            }

            if (!root.TryGetProperty("ReviewError", out var reviewError) ||
                (reviewError.ValueKind != JsonValueKind.Null &&
                 reviewError.ValueKind != JsonValueKind.String))
            {
                errors.Add("AI review error field is invalid.");
            }
            else
            {
                var actualError = reviewError.ValueKind == JsonValueKind.Null
                    ? null
                    : reviewError.GetString();

                if (!string.Equals(
                        actualError,
                        reportItem.ReviewError,
                        StringComparison.Ordinal))
                {
                    errors.Add("AI review error differs from report.");
                }
            }


            if (audit.AIQualityStatus !=
                reportItem.AIQualityStatus)
            {
                errors.Add(
                    "AI quality status differs from report.");
            }

            if (audit.AIReviewedAt is null)
            {
                errors.Add("AI review timestamp is missing.");
            }

            if (!string.Equals(
                    audit.AIReviewSourceHash,
                    reportItem.SourceHash,
                    StringComparison.Ordinal))
            {
                errors.Add("AI review source hash differs.");
            }
        }
        catch (JsonException)
        {
            errors.Add("AI review JSON is invalid.");
        }

        return errors;
    }
}
