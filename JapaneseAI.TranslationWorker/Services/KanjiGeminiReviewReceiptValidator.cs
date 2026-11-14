using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using JapaneseAI.TranslationWorker.Models;

namespace JapaneseAI.TranslationWorker.Services;

public static class KanjiGeminiReviewInputHashHelper
{
    public static string Compute(
        int kanjiId,
        string kanji,
        string englishMeanings,
        IReadOnlyList<string> vietnameseMeanings)
    {
        ArgumentNullException.ThrowIfNull(kanji);
        ArgumentNullException.ThrowIfNull(englishMeanings);
        ArgumentNullException.ThrowIfNull(vietnameseMeanings);

        if (kanjiId <= 0 ||
            string.IsNullOrWhiteSpace(kanji) ||
            string.IsNullOrWhiteSpace(englishMeanings) ||
            vietnameseMeanings.Count == 0 ||
            vietnameseMeanings.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException(
                "Invalid Gemini review source input.");
        }

        static string Normalize(string value) =>
            value.Trim().Normalize(NormalizationForm.FormC);

        var json = JsonSerializer.Serialize(new
        {
            Version = 1,
            KanjiId = kanjiId,
            Kanji = Normalize(kanji),
            EnglishMeanings = Normalize(englishMeanings),
            VietnameseMeanings =
                vietnameseMeanings.Select(Normalize).ToArray()
        });

        var hash = SHA256.HashData(
            Encoding.UTF8.GetBytes(json));

        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}

public static class KanjiGeminiReviewReceiptValidator
{
    public static bool MatchesRecord(
        KanjiGeminiReviewReceipt? receipt,
        KanjiQualityReviewRecord record)
    {
        if (receipt?.SourceHash is null ||
            record.EnglishMeanings is null ||
            record.VietnameseMeanings is null ||
            record.SuggestedMeanings is null ||
            Validate(receipt, record.KanjiId, record.Kanji,
                string.Join("; ", record.EnglishMeanings), record.VietnameseMeanings).Count > 0)
        {
            return false;
        }

        var review = receipt.TrustedReview.Review;
        return receipt.SourceHash == KanjiReviewHashHelper.Compute(
                   record.Kanji, record.EnglishMeanings, record.VietnameseMeanings)
            && record.AIQualityStatus is "Approved" or "NeedsReview"
            && string.IsNullOrWhiteSpace(record.ReviewError)
            && record.ReviewReason == review.Reason
            && record.SuggestedMeanings.SequenceEqual(review.SuggestedMeanings ?? [])
            && (!record.IsAIApproved || review.IsApproved);
    }

    public static List<string> Validate(
        KanjiGeminiReviewReceipt? receipt,
        int expectedKanjiId,
        string expectedKanji,
        string expectedEnglishMeanings,
        IReadOnlyList<string> expectedVietnameseMeanings)
    {
        var errors = new List<string>();

        if (receipt is null)
        {
            errors.Add("Gemini review receipt is missing.");
            return errors;
        }

        if (receipt.KanjiId != expectedKanjiId)
        {
            errors.Add("Receipt KanjiId mismatch.");
        }

        string expectedInputHash;

        try
        {
            expectedInputHash =
                KanjiGeminiReviewInputHashHelper.Compute(
                    expectedKanjiId,
                    expectedKanji,
                    expectedEnglishMeanings,
                    expectedVietnameseMeanings);
        }
        catch (ArgumentException)
        {
            errors.Add("Expected review input is invalid.");
            return errors;
        }

        if (!string.Equals(
            receipt.InputHash,
            expectedInputHash,
            StringComparison.Ordinal))
        {
            errors.Add("Gemini review input hash mismatch.");
        }

        var trusted = receipt.TrustedReview;

        errors.AddRange(
            KanjiTrustedReviewIntegrityValidator.Validate(trusted));

        if (trusted?.Review is null ||
            trusted.Provenance is null)
        {
            return errors;
        }

        if (trusted.Review.KanjiId != expectedKanjiId)
        {
            errors.Add("Review KanjiId mismatch.");
        }

        if (!receipt.MatchesIssuedProvenance(trusted.Provenance))
        {
            errors.Add("Receipt provenance changed after issuance.");
        }

        try
        {
            var currentReviewHash =
                KanjiReviewResultHashHelper.Compute(trusted.Review);

            if (!string.Equals(
                receipt.ReviewHash,
                currentReviewHash,
                StringComparison.Ordinal))
            {
                errors.Add("Receipt review hash mismatch.");
            }

            if (!string.Equals(
                receipt.ReviewHash,
                trusted.Provenance.ReviewResultHash,
                StringComparison.Ordinal))
            {
                errors.Add("Receipt provenance hash mismatch.");
            }
        }
        catch (Exception ex) when (
            ex is ArgumentException ||
            ex is InvalidOperationException ||
            ex is NullReferenceException)
        {
            errors.Add("Receipt review content is invalid.");
        }

        return errors;
    }
}
