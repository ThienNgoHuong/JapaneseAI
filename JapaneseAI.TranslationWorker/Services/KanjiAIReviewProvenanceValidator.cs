
using JapaneseAI.TranslationWorker.Models;

namespace JapaneseAI.TranslationWorker.Services;

public static class KanjiAIReviewProvenanceValidator
{
    public static List<string> Validate(
        KanjiAIReviewProvenance? provenance)
    {
        var errors = new List<string>();

        if (provenance is null)
        {
            errors.Add("AI review provenance is missing.");
            return errors;
        }

        if (provenance.IsSimulation)
        {
            errors.Add("Simulated AI review is not eligible.");
        }

        if (provenance.SourceType != "GeminiApi")
        {
            errors.Add("AI review source is not GeminiApi.");
        }

        if (!string.Equals(
                provenance.Provider,
                "Google",
                StringComparison.Ordinal))
        {
            errors.Add("AI review provider is invalid.");
        }

        if (string.IsNullOrWhiteSpace(provenance.Model))
        {
            errors.Add("AI review model is missing.");
        }

        if (!Guid.TryParse(
                provenance.ExecutionId,
                out var executionId) ||
            executionId == Guid.Empty)
        {
            errors.Add("AI review execution ID is invalid.");
        }

        if (provenance.ExecutedAtUtc == default ||
            provenance.ExecutedAtUtc.Kind != DateTimeKind.Utc ||
            provenance.ExecutedAtUtc > DateTime.UtcNow)
        {
            errors.Add("AI review execution timestamp is invalid.");
        }

        return errors;
    }
}
