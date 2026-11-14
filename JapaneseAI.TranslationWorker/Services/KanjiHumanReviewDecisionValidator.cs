
using JapaneseAI.TranslationWorker.Models;

namespace JapaneseAI.TranslationWorker.Services;

public static class KanjiHumanReviewDecisionValidator
{
    public static List<string> Validate(
        KanjiHumanReviewDecision? decision)
    {
        var errors = new List<string>();

        if (decision is null)
        {
            errors.Add("Human review decision is missing.");
            return errors;
        }

        if (decision.KanjiId <= 0)
        {
            errors.Add("KanjiId must be positive.");
        }

        if (string.IsNullOrWhiteSpace(decision.Kanji))
        {
            errors.Add("Kanji is required.");
        }

        var allowedDecisions = new[]
        {
            "Approved",
            "Rejected",
            "NeedsCorrection"
        };

        if (!allowedDecisions.Contains(
                decision.Decision,
                StringComparer.Ordinal))
        {
            errors.Add("Invalid human review decision.");
        }

        if (string.IsNullOrWhiteSpace(decision.SourceHash) ||
            decision.SourceHash.Length != 64 ||
            !decision.SourceHash.All(
                c => c is >= '0' and <= '9'
                    or >= 'a' and <= 'f'))
        {
            errors.Add("SourceHash must be 64 lowercase hexadecimal characters.");
        }

        if (decision.DecidedAtUtc == default ||
            decision.DecidedAtUtc.Kind != DateTimeKind.Utc)
        {
            errors.Add("DecidedAtUtc must be a valid UTC timestamp.");
        }

        if (decision.Decision is "Rejected" or "NeedsCorrection" &&
            string.IsNullOrWhiteSpace(decision.ReviewerNote))
        {
            errors.Add(
                "ReviewerNote is required for Rejected or NeedsCorrection.");
        }

        if (decision.Decision == "NeedsCorrection")
        {
            if (decision.CorrectedMeanings is null ||
                decision.CorrectedMeanings.Count == 0 ||
                decision.CorrectedMeanings.Any(string.IsNullOrWhiteSpace))
            {
                errors.Add(
                    "NeedsCorrection requires non-empty corrected meanings.");
            }
        }
        else if (decision.CorrectedMeanings is { Count: > 0 })
        {
            errors.Add(
                "CorrectedMeanings is only allowed for NeedsCorrection.");
        }

        return errors;
    }
}
