
using System;
using System.Collections.Generic;
using System.Linq;
using JapaneseAI.TranslationWorker.Models;
using JapaneseAI.TranslationWorker.Services;
using Xunit;

[Trait("Category","Unit")]
public sealed class KanjiHumanReviewPreviewBuilderTests
{
    [Fact]
    public void Build_NullReport_ReturnsEmptyList()
    {
        var result = KanjiHumanReviewPreviewBuilder.Build(null);

        Assert.Empty(result);
    }

    [Fact]
    public void Build_EmptyReport_ReturnsEmptyList()
    {
        var report = new KanjiBatchReviewReport();

        var result = KanjiHumanReviewPreviewBuilder.Build(report);

        Assert.Empty(result);
    }

    [Fact]
    public void Build_MissingMeanings_BlocksPreview()
    {
        var item = CreateValidItem();
        item.VietnameseMeanings.Clear();

        var result = KanjiHumanReviewPreviewBuilder.Build(
            CreateReport(item));

        var preview = Assert.Single(result);

        Assert.False(preview.CanProceedToDatabaseVerification);
        Assert.Equal("BlockedByReport", preview.PreviewStatus);
        Assert.Contains(preview.Warnings,
            x => x.Contains("Source meanings"));
    }

    [Fact]
    public void Build_NotReviewed_BlocksPreview()
    {
        var item = CreateValidItem();
        item.AIQualityStatus = "NotReviewed";

        var result = KanjiHumanReviewPreviewBuilder.Build(
            CreateReport(item));

        var preview = Assert.Single(result);

        Assert.False(preview.CanProceedToDatabaseVerification);
        Assert.Equal("BlockedByReport", preview.PreviewStatus);
    }

    [Fact]
    public void Build_FailedSafetyCheck_BlocksPreview()
    {
        var item = CreateValidItem();
        item.TransactionCheckPassed = false;

        var result = KanjiHumanReviewPreviewBuilder.Build(
            CreateReport(item));

        var preview = Assert.Single(result);

        Assert.False(preview.CanProceedToDatabaseVerification);
        Assert.Contains(preview.Warnings,
            x => x.Contains("safety checks"));
    }

    [Fact]
    public void Build_InvalidSourceHash_BlocksPreview()
    {
        var item = CreateValidItem();
        item.SourceHash = "invalid-hash";

        var result = KanjiHumanReviewPreviewBuilder.Build(
            CreateReport(item));

        var preview = Assert.Single(result);

        Assert.False(preview.CanProceedToDatabaseVerification);
        Assert.Contains(preview.Warnings,
            x => x.Contains("SourceHash is invalid"));
    }

    [Fact]
    public void Build_ChangedMeanings_BlocksPreview()
    {
        var item = CreateValidItem();

        // Thay đổi nội dung nhưng giữ hash cũ.
        item.VietnameseMeanings[0] = "nghĩa đã bị thay đổi";

        var result = KanjiHumanReviewPreviewBuilder.Build(
            CreateReport(item));

        var preview = Assert.Single(result);

        Assert.False(preview.CanProceedToDatabaseVerification);
        Assert.Contains(preview.Warnings,
            x => x.Contains("does not match report content"));
    }

    [Fact]
    public void Build_ReviewError_BlocksPreview()
    {
        var item = CreateValidItem();
        item.ReviewError = "Gemini request failed";

        var result = KanjiHumanReviewPreviewBuilder.Build(
            CreateReport(item));

        var preview = Assert.Single(result);

        Assert.False(preview.CanProceedToDatabaseVerification);
        Assert.Contains(preview.Warnings,
            x => x.Contains("AI review reported an error"));
    }

    [Fact]
    public void Build_QualityWarning_BlocksPreview()
    {
        var item = CreateValidItem();
        item.QualityWarnings.Add("Missing nuance");

        var result = KanjiHumanReviewPreviewBuilder.Build(
            CreateReport(item));

        var preview = Assert.Single(result);

        Assert.False(preview.CanProceedToDatabaseVerification);
        Assert.Contains("Missing nuance", preview.Warnings);
    }

    [Theory]
    [InlineData("Approved")]
    [InlineData("NeedsReview")]
    public void Build_ValidReport_RequiresDatabaseVerification(
        string aiQualityStatus)
    {
        var item = CreateValidItem();
        item.AIQualityStatus = aiQualityStatus;

        var result = KanjiHumanReviewPreviewBuilder.Build(
            CreateReport(item));

        var preview = Assert.Single(result);

        Assert.True(preview.CanProceedToDatabaseVerification);
        Assert.Equal(
            "RequiresDatabaseVerification",
            preview.PreviewStatus);

        Assert.Empty(preview.Warnings);
        Assert.Equal(item.KanjiId, preview.KanjiId);
        Assert.Equal(item.Kanji, preview.Kanji);
        Assert.Equal(item.VietnameseMeanings, preview.VietnameseMeanings);
    }

    private static KanjiBatchReviewReport CreateReport(
        KanjiBatchReviewReportItem item)
    {
        return new KanjiBatchReviewReport
        {
            DryRun = true,
            Items = new List<KanjiBatchReviewReportItem>
            {
                item
            }
        };
    }

    private static KanjiBatchReviewReportItem CreateValidItem()
    {
        var english = new List<string>
        {
            "love",
            "affection"
        };

        var vietnamese = new List<string>
        {
            "tình yêu",
            "tình cảm"
        };

        const string kanji = "愛";

        return new KanjiBatchReviewReportItem
        {
            KanjiId = 6,
            Kanji = kanji,
            EnglishMeanings = english,
            VietnameseMeanings = vietnamese,
            AIQualityStatus = "Approved",
            IsAIApproved = true,
            ReviewReason = "Meanings are consistent.",
            SourceHash = KanjiReviewHashHelper.Compute(
                kanji,
                english,
                vietnamese),
            AuditMatched = true,
            SaverDryRunAccepted = true,
            TransactionCheckPassed = true
        };
    }
}
