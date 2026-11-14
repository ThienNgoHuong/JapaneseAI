using JapaneseAI.TranslationWorker.Models;

namespace JapaneseAI.TranslationWorker.Services;

public static class KanjiTrustedReviewIntegrityValidator
{
    public static List<string> Validate(
        KanjiTrustedReviewResult? trusted)
    {
        var errors = new List<string>();

        if (trusted is null)
        {
            errors.Add("Trusted review result is missing.");
            return errors;
        }

        if (trusted.Review is null)
        {
            errors.Add("Review result is missing.");
            return errors;
        }

        if (trusted.Provenance is null)
        {
            errors.Add("Review provenance is missing.");
            return errors;
        }

        errors.AddRange(
            KanjiAIReviewProvenanceValidator.Validate(
                trusted.Provenance));

        string computedHash;

        try
        {
            computedHash =
                KanjiReviewResultHashHelper.Compute(
                    trusted.Review);
        }
        catch (Exception ex) when (
            ex is ArgumentException ||
            ex is InvalidOperationException ||
            ex is NullReferenceException)
        {
            errors.Add(
                "Review result cannot be hashed.");
            return errors;
        }

        if (!string.Equals(
                trusted.Provenance.ReviewResultHash,
                computedHash,
                StringComparison.Ordinal))
        {
            errors.Add(
                "ReviewResultHash does not match review content.");
        }

        if (trusted.Review.KanjiId <= 0)
            errors.Add("Invalid KanjiId.");

        if (string.IsNullOrWhiteSpace(
                trusted.Review.Reason))
        {
            errors.Add("Review reason is missing.");
        }

        if (trusted.Review.IsApproved &&
            trusted.Review.SuggestedMeanings?.Count > 0)
        {
            errors.Add(
                "Approved review contains suggested meanings.");
        }

        if (!trusted.Review.IsApproved &&
            (trusted.Review.SuggestedMeanings is null ||
             trusted.Review.SuggestedMeanings.Count == 0))
        {
            errors.Add(
                "Rejected review has no suggested meanings.");
        }

        return errors;
    }
}
