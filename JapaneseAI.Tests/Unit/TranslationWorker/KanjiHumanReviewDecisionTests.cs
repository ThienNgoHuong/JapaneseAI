
using JapaneseAI.TranslationWorker.Models;
using JapaneseAI.TranslationWorker.Services;
using Xunit;

namespace JapaneseAI.TranslationWorker.Tests;

[Trait("Category","Unit")]
public sealed class KanjiHumanReviewDecisionTests
{
    private const string ValidHash =
        "2826be0aebb267df854e1805b255a78a912d3df6c23d8e5cd3a91b4fba066669";

    private static KanjiHumanReviewDecision CreateDecision(
        string status,
        string note = "",
        List<string>? correctedMeanings = null)
    {
        return new KanjiHumanReviewDecision
        {
            KanjiId = 1,
            Kanji = "亜",
            Decision = status,
            ReviewerNote = note,
            CorrectedMeanings = correctedMeanings ?? new(),
            SourceHash = ValidHash,
            DecidedAtUtc = DateTime.UtcNow
        };
    }

    [Fact]
    public void ValidApproved_IsAccepted()
    {
        Assert.Empty(
            KanjiHumanReviewDecisionValidator.Validate(
                CreateDecision("Approved")));
    }

    [Fact]
    public void ValidRejected_IsAccepted()
    {
        Assert.Empty(
            KanjiHumanReviewDecisionValidator.Validate(
                CreateDecision(
                    "Rejected",
                    "Bản dịch không chính xác.")));
    }

    [Fact]
    public void ValidNeedsCorrection_IsAccepted()
    {
        var decision = CreateDecision(
            "NeedsCorrection",
            "Thiếu giải thích hậu tố -ous.",
            new List<string>
            {
                "châu Á",
                "hạng nhì",
                "đứng sau",
                "hậu tố -ous"
            });

        Assert.Empty(
            KanjiHumanReviewDecisionValidator.Validate(decision));
    }

    [Fact]
    public void RejectedWithoutNote_IsBlocked()
    {
        Assert.NotEmpty(
            KanjiHumanReviewDecisionValidator.Validate(
                CreateDecision("Rejected")));
    }

    [Fact]
    public void NeedsCorrectionWithoutMeanings_IsBlocked()
    {
        Assert.NotEmpty(
            KanjiHumanReviewDecisionValidator.Validate(
                CreateDecision(
                    "NeedsCorrection",
                    "Cần bổ sung nghĩa.")));
    }

    [Fact]
    public void InvalidSourceHash_IsBlocked()
    {
        var decision = CreateDecision("Approved");
        decision.SourceHash = "INVALID";

        Assert.NotEmpty(
            KanjiHumanReviewDecisionValidator.Validate(decision));
    }
}
