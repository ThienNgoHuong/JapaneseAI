
using JapaneseAI.TranslationWorker.Models;
using JapaneseAI.TranslationWorker.Services;
using Xunit;

namespace JapaneseAI.TranslationWorker.Tests;

[Trait("Category","Unit")]
public sealed class KanjiHumanReviewSourceTests
{
    private static readonly List<string> English = new()
    {
        "Asia", "rank next", "come after", "-ous"
    };

    private static readonly List<string> Vietnamese = new()
    {
        "châu Á", "hạng nhì", "đứng sau"
    };

    private static string SourceHash =>
        KanjiReviewHashHelper.Compute(
            "亜", English, Vietnamese);

    private static KanjiBatchReviewReportItem CreateReport() => new()
    {
        KanjiId = 1,
        Kanji = "亜",
        EnglishMeanings = English.ToList(),
        VietnameseMeanings = Vietnamese.ToList(),
        AIQualityStatus = "NeedsReview",
        IsAIApproved = false,
        ReviewReason = "Missing suffix explanation.",
        SourceHash = SourceHash,
        AuditMatched = true,
        SaverDryRunAccepted = true,
        TransactionCheckPassed = true
    };

    private static KanjiHumanReviewDecision CreateDecision() => new()
    {
        KanjiId = 1,
        Kanji = "亜",
        Decision = "NeedsCorrection",
        ReviewerNote = "Thiếu giải thích hậu tố -ous.",
        CorrectedMeanings = new List<string>
        {
            "châu Á",
            "hạng nhì",
            "đứng sau",
            "hậu tố -ous"
        },
        SourceHash = SourceHash,
        DecidedAtUtc = DateTime.UtcNow
    };

    private static void AssertValid(
        KanjiHumanReviewDecision decision,
        KanjiBatchReviewReportItem report)
    {
        Assert.Empty(
            KanjiHumanReviewSourceValidator.Validate(
                decision, report));
    }

    private static void AssertInvalid(
        KanjiHumanReviewDecision decision,
        KanjiBatchReviewReportItem report)
    {
        Assert.NotEmpty(
            KanjiHumanReviewSourceValidator.Validate(
                decision, report));
    }

    [Fact]
    public void MatchingSource_IsAccepted()
    {
        AssertValid(CreateDecision(), CreateReport());
    }

    [Fact]
    public void ChangedTranslation_IsDetected()
    {
        var report = CreateReport();
        report.VietnameseMeanings[0] = "nghĩa đã thay đổi";

        AssertInvalid(CreateDecision(), report);
    }

    [Fact]
    public void ChangedEnglish_IsDetected()
    {
        var report = CreateReport();
        report.EnglishMeanings.Add("new meaning");

        AssertInvalid(CreateDecision(), report);
    }

    [Fact]
    public void WrongSourceHash_IsDetected()
    {
        var decision = CreateDecision();
        decision.SourceHash = new string('a', 64);

        AssertInvalid(decision, CreateReport());
    }

    [Fact]
    public void WrongKanjiId_IsDetected()
    {
        var decision = CreateDecision();
        decision.KanjiId = 6;

        AssertInvalid(decision, CreateReport());
    }

    [Fact]
    public void UnsafeReport_IsRejected()
    {
        var report = CreateReport();
        report.TransactionCheckPassed = false;

        AssertInvalid(CreateDecision(), report);
    }

    [Fact]
    public void ReviewError_IsRejected()
    {
        var report = CreateReport();
        report.AIQualityStatus = "ReviewError";

        AssertInvalid(CreateDecision(), report);
    }
}
