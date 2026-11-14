using JapaneseAI.TranslationWorker.Models;

namespace JapaneseAI.TranslationWorker.Models;

// Represents a result issued by the application's Gemini HTTP pipeline.
// This is NOT a cryptographic attestation from Google.
public sealed class KanjiGeminiReviewReceipt
{
    internal KanjiGeminiReviewReceipt(
        KanjiTrustedReviewResult trustedReview,
        int kanjiId,
        string inputHash,
        string reviewHash)
    {
        TrustedReview = trustedReview;
        KanjiId = kanjiId;
        InputHash = inputHash;
        ReviewHash = reviewHash;
        IssuedAtUtc = DateTime.UtcNow;
    }

    public KanjiTrustedReviewResult TrustedReview { get; }

    public int KanjiId { get; }

    public string InputHash { get; }

    public string ReviewHash { get; }

    public DateTime IssuedAtUtc { get; }
}
