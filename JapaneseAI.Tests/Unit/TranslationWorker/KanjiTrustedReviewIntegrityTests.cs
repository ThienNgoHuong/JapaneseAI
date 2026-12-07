using JapaneseAI.TranslationWorker.Models;
using JapaneseAI.TranslationWorker.Services;
using Xunit;

namespace JapaneseAI.TranslationWorker.Tests;

[Trait("Category","Unit")]
public sealed class KanjiTrustedReviewIntegrityTests
{
    private static KanjiReviewResult CreateReview() => new()
    {
        KanjiId = 6,
        IsApproved = true,
        Reason = "Các nghĩa tiếng Việt phù hợp.",
        SuggestedMeanings = new()
    };

    private static KanjiTrustedReviewResult CreateResult(
        Action<KanjiReviewResult>? modifyReview = null,
        Action<KanjiAIReviewProvenance>? modifyProvenance = null)
    {
        var review = CreateReview();
        modifyReview?.Invoke(review);

        var provenance = new KanjiAIReviewProvenance
        {
            SourceType = "GeminiApi",
            Provider = "Google",
            Model = "gemini-3.5-flash-lite",
            ExecutionId = Guid.NewGuid().ToString("D"),
            ExecutedAtUtc = DateTime.UtcNow,
            IsSimulation = false,
            ReviewResultHash =
                KanjiReviewResultHashHelper.Compute(review)
        };

        modifyProvenance?.Invoke(provenance);

        return new KanjiTrustedReviewResult
        {
            Review = review,
            Provenance = provenance
        };
    }

    [Fact]
    public void ConsistentSyntheticResult_PassesIntegrityCheck()
    {
        Assert.Empty(
            KanjiTrustedReviewIntegrityValidator.Validate(
                CreateResult()));
    }

    [Fact]
    public void NullResult_IsBlocked()
    {
        Assert.NotEmpty(
            KanjiTrustedReviewIntegrityValidator.Validate(null));
    }

    [Fact]
    public void MissingReview_IsBlocked()
    {
        var result = new KanjiTrustedReviewResult
        {
            Review = null!,
            Provenance = CreateResult().Provenance
        };

        Assert.NotEmpty(
            KanjiTrustedReviewIntegrityValidator.Validate(result));
    }

    [Fact]
    public void MissingProvenance_IsBlocked()
    {
        var result = new KanjiTrustedReviewResult
        {
            Review = CreateReview(),
            Provenance = null!
        };

        Assert.NotEmpty(
            KanjiTrustedReviewIntegrityValidator.Validate(result));
    }

    [Fact]
    public void ModifiedHash_IsBlocked()
    {
        var result = CreateResult(
            modifyProvenance: p =>
                p.ReviewResultHash = new string('a', 64));

        Assert.Contains(
            KanjiTrustedReviewIntegrityValidator.Validate(result),
            e => e.Contains("ReviewResultHash"));
    }

    [Fact]
    public void Simulation_IsBlocked()
    {
        var result = CreateResult(
            modifyProvenance: p => p.IsSimulation = true);

        Assert.NotEmpty(
            KanjiTrustedReviewIntegrityValidator.Validate(result));
    }

    [Fact]
    public void FakeProvider_IsBlocked()
    {
        var result = CreateResult(
            modifyProvenance: p => p.Provider = "Unknown");

        Assert.NotEmpty(
            KanjiTrustedReviewIntegrityValidator.Validate(result));
    }

    [Fact]
    public void MissingReason_IsBlocked()
    {
        var result = CreateResult(
            modifyReview: r => r.Reason = "");

        Assert.NotEmpty(
            KanjiTrustedReviewIntegrityValidator.Validate(result));
    }
}
