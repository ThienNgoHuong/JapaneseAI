
using JapaneseAI.TranslationWorker.Models;
using JapaneseAI.TranslationWorker.Services;
using Xunit;

namespace JapaneseAI.TranslationWorker.Tests;

[Trait("Category","Unit")]
public sealed class KanjiReviewProvenanceTests
{
    private static KanjiAIReviewProvenance CreateProvenance() => new()
    {
        SourceType = "GeminiApi",
        Provider = "Google",
        Model = "gemini-3.5-flash-lite",
        ExecutionId = Guid.NewGuid().ToString("D"),
        ExecutedAtUtc = DateTime.UtcNow,
        IsSimulation = false
    };

    private static KanjiReviewResult CreateReview() => new()
    {
        KanjiId = 1,
        IsApproved = false,
        Reason = "Thiếu giải thích hậu tố -ous.",
        SuggestedMeanings = new List<string>
        {
            "hậu tố tạo tính từ"
        }
    };

    private static void AssertValid(KanjiAIReviewProvenance? provenance)
    {
        Assert.Empty(
            KanjiAIReviewProvenanceValidator.Validate(provenance));
    }

    private static void AssertInvalid(KanjiAIReviewProvenance? provenance)
    {
        Assert.NotEmpty(
            KanjiAIReviewProvenanceValidator.Validate(provenance));
    }

    // === Provenance validator: 12 tests ===

    [Fact]
    public void StructurallyValidMetadata_IsAccepted()
    {
        // Chỉ hợp lệ về cấu trúc, không chứng minh Gemini đã chạy.
        AssertValid(CreateProvenance());
    }

    [Fact]
    public void MissingProvenance_IsRejected()
    {
        AssertInvalid(null);
    }

    [Fact]
    public void Simulation_IsRejected()
    {
        var value = CreateProvenance();
        value.SourceType = "Simulation";
        value.IsSimulation = true;

        AssertInvalid(value);
    }

    [Fact]
    public void UnknownSource_IsRejected()
    {
        var value = CreateProvenance();
        value.SourceType = "Unknown";

        AssertInvalid(value);
    }

    [Fact]
    public void WrongProvider_IsRejected()
    {
        var value = CreateProvenance();
        value.Provider = "Unknown";

        AssertInvalid(value);
    }

    [Fact]
    public void MissingModel_IsRejected()
    {
        var value = CreateProvenance();
        value.Model = "";

        AssertInvalid(value);
    }

    [Fact]
    public void InvalidExecutionId_IsRejected()
    {
        var value = CreateProvenance();
        value.ExecutionId = "not-a-guid";

        AssertInvalid(value);
    }

    [Fact]
    public void EmptyExecutionId_IsRejected()
    {
        var value = CreateProvenance();
        value.ExecutionId = Guid.Empty.ToString();

        AssertInvalid(value);
    }

    [Fact]
    public void MissingTimestamp_IsRejected()
    {
        var value = CreateProvenance();
        value.ExecutedAtUtc = default;

        AssertInvalid(value);
    }

    [Fact]
    public void FutureTimestamp_IsRejected()
    {
        var value = CreateProvenance();
        value.ExecutedAtUtc = DateTime.UtcNow.AddDays(1);

        AssertInvalid(value);
    }

    [Fact]
    public void NonUtcTimestamp_IsRejected()
    {
        var value = CreateProvenance();
        value.ExecutedAtUtc = DateTime.SpecifyKind(
            DateTime.UtcNow,
            DateTimeKind.Local);

        AssertInvalid(value);
    }

    [Fact]
    public void DefaultProvenance_IsRejected()
    {
        AssertInvalid(new KanjiAIReviewProvenance());
    }

    // === Trusted review result: 9 tests ===

    [Fact]
    public void TrustedResult_PreservesKanjiId()
    {
        var trusted = CreateTrustedResult();

        Assert.Equal(1, trusted.Review.KanjiId);
    }

    [Fact]
    public void TrustedResult_PreservesDecision()
    {
        var trusted = CreateTrustedResult();

        Assert.False(trusted.Review.IsApproved);
    }

    [Fact]
    public void TrustedResult_PreservesReason()
    {
        var trusted = CreateTrustedResult();

        Assert.Equal(
            "Thiếu giải thích hậu tố -ous.",
            trusted.Review.Reason);
    }

    [Fact]
    public void TrustedResult_PreservesSuggestions()
    {
        var trusted = CreateTrustedResult();

        Assert.Equal(
            new[] { "hậu tố tạo tính từ" },
            trusted.Review.SuggestedMeanings);
    }

    [Fact]
    public void TrustedResult_PreservesProvenance()
    {
        var provenance = CreateProvenance();

        var trusted = new KanjiTrustedReviewResult
        {
            Review = CreateReview(),
            Provenance = provenance
        };

        Assert.Same(provenance, trusted.Provenance);
    }

    [Fact]
    public void TrustedResult_ProvenanceMetadataIsValid()
    {
        var trusted = CreateTrustedResult();

        AssertValid(trusted.Provenance);
    }

    [Fact]
    public void TrustedResult_SimulationIsRejected()
    {
        var value = CreateProvenance();
        value.IsSimulation = true;
        value.SourceType = "Simulation";

        AssertInvalid(value);
    }

    [Fact]
    public void TrustedResult_DefaultProvenanceIsRejected()
    {
        AssertInvalid(new KanjiAIReviewProvenance());
    }

    [Fact]
    public void TrustedResult_ManualConstructionIsPossible()
    {
        // Đây là giới hạn thiết kế, không phải bằng chứng đáng tin.
        var trusted = CreateTrustedResult();

        Assert.NotNull(trusted.Review);
        Assert.NotNull(trusted.Provenance);
    }

    private static KanjiTrustedReviewResult CreateTrustedResult()
    {
        return new KanjiTrustedReviewResult
        {
            Review = CreateReview(),
            Provenance = CreateProvenance()
        };
    }
}
