using JapaneseAI.BLL.Translation.Models;

namespace JapaneseAI.BLL.Translation.Models;
// Represents a result issued by the application's Gemini HTTP pipeline.
// This is NOT a cryptographic attestation from Google.
public sealed class KanjiGeminiReviewReceipt
{
    private readonly (string SourceType, string Provider, string Model, string ExecutionId, DateTime ExecutedAtUtc, bool IsSimulation) _issuedProvenance;
    internal KanjiGeminiReviewReceipt(
        KanjiTrustedReviewResult trustedReview,
        int kanjiId,
        string inputHash,
        string reviewHash,
        string? sourceHash)
    {
        TrustedReview = trustedReview;
        KanjiId = kanjiId;
        InputHash = inputHash;
        ReviewHash = reviewHash;
        SourceHash = sourceHash;
        IssuedAtUtc = DateTime.UtcNow;
        _issuedProvenance = GetProvenanceIdentity(trustedReview.Provenance);
    }

    public KanjiTrustedReviewResult TrustedReview
    {
        get;
    }
    public int KanjiId
    {
        get;
    }
    public string InputHash
    {
        get;
    }
    public string ReviewHash
    {
        get;
    }
    internal string? SourceHash
    {
        get;
    }
    public DateTime IssuedAtUtc
    {
        get;
    }

    internal bool MatchesIssuedProvenance(KanjiAIReviewProvenance provenance) => _issuedProvenance == GetProvenanceIdentity(provenance);
    private static (string, string, string, string, DateTime, bool) GetProvenanceIdentity(KanjiAIReviewProvenance provenance) =>
        (provenance.SourceType, provenance.Provider, provenance.Model, provenance.ExecutionId, provenance.ExecutedAtUtc, provenance.IsSimulation);
}
