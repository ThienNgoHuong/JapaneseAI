using JapaneseAI.TranslationWorker.Models;
using JapaneseAI.TranslationWorker.Services;
using Xunit;

namespace JapaneseAI.TranslationWorker.Tests;

[Trait("Category","Unit")]
public sealed class KanjiBatchReportValidatorTests
{
    private static KanjiBatchReviewReport CreateReport()
    {
        var english = new List<string>
        {
            "love", "affection", "favourite"
        };
        var vietnamese = new List<string>
        {
            "yêu", "tình yêu", "tình cảm", "ưa thích"
        };

        return new KanjiBatchReviewReport
        {
            DryRun = true,
            Items = new()
            {
                new KanjiBatchReviewReportItem
                {
                    KanjiId = 6,
                    Kanji = "愛",
                    EnglishMeanings = english,
                    VietnameseMeanings = vietnamese,
                    AIQualityStatus = "Approved",
                    IsAIApproved = true,
                    ReviewReason = "Test approval.",
                    SourceHash = KanjiReviewHashHelper.Compute(
                        "愛", english, vietnamese),
                    AuditMatched = true,
                    SaverDryRunAccepted = true,
                    TransactionCheckPassed = true
                }
            }
        };
    }

    [Fact]
    public void ValidReport_IsAccepted()
    {
        Assert.True(
            KanjiBatchReviewReportValidator.Validate(
                CreateReport()).IsValid);
    }

    [Fact]
    public void ModifiedTranslation_IsDetected()
    {
        var report = CreateReport();
        report.Items[0].VietnameseMeanings[0] = "nghĩa đã bị thay đổi";

        var result = KanjiBatchReviewReportValidator.Validate(report);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors,
            e => e.Contains("SourceHash mismatch"));
    }

    [Fact]
    public void InvalidHashFormat_IsDetected()
    {
        var report = CreateReport();
        report.Items[0].SourceHash = "INVALID";

        var result = KanjiBatchReviewReportValidator.Validate(report);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors,
            e => e.Contains("Invalid SourceHash format"));
    }

    [Fact]
    public void UnsafeReviewError_IsDetected()
    {
        var report = CreateReport();
        report.Items[0].AIQualityStatus = "ReviewError";
        report.Items[0].IsAIApproved = false;
        report.Items[0].ReviewError = "Simulated failure.";

        var result = KanjiBatchReviewReportValidator.Validate(report);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors,
            e => e.Contains("Unsafe ReviewError item"));
    }

    [Fact]
    public void ValidSkippedItem_IsAccepted()
    {
        var report = new KanjiBatchReviewReport
        {
            DryRun = true,
            Items = new()
            {
                new KanjiBatchReviewReportItem
                {
                    KanjiId = 900001,
                    AIQualityStatus = "Skipped",
                    IsAIApproved = false,
                    ReviewReason = "Kanji not found.",
                    SourceHash = string.Empty,
                    AuditMatched = false,
                    SaverDryRunAccepted = false,
                    TransactionCheckPassed = false
                }
            }
        };

        Assert.True(
            KanjiBatchReviewReportValidator.Validate(report).IsValid);
    }
}
