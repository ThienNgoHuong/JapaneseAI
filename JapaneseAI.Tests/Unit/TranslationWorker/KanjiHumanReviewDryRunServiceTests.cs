
using System;
using System.Collections.Generic;
using JapaneseAI.DAL.Entities;
using JapaneseAI.TranslationWorker.Models;
using JapaneseAI.TranslationWorker.Services;
using Xunit;

[Trait("Category","Unit")]
public sealed class KanjiHumanReviewDryRunServiceTests
{
    [Fact]
    public void Evaluate_NullDecision_IsRejected()
    {
        var result = KanjiHumanReviewDryRunService.Evaluate(
            null, null, null, null, null);

        Assert.False(result.IsAccepted);
        Assert.False(result.DatabaseWritten);
        Assert.Equal("DryRunRejected", result.Status);
        Assert.NotEmpty(result.Errors);
    }

    [Fact]
    public void Evaluate_MissingAudit_IsRejected()
    {
        var (decision, report, _, english, vietnamese) =
            CreateValidInputs();

        var result = KanjiHumanReviewDryRunService.Evaluate(
            decision, report, null, english, vietnamese);

        Assert.False(result.IsAccepted);
        Assert.False(result.DatabaseWritten);
        Assert.Contains(
            "Audit record is missing.",
            result.Errors);
    }

    [Fact]
    public void Evaluate_NotReviewedAudit_IsRejected()
    {
        var (decision, report, audit, english, vietnamese) =
            CreateValidInputs();

        audit.AIQualityStatus = "NotReviewed";

        var result = KanjiHumanReviewDryRunService.Evaluate(
            decision, report, audit, english, vietnamese);

        Assert.False(result.IsAccepted);
        Assert.False(result.DatabaseWritten);
        Assert.Contains(
            "Audit has no persisted eligible AI review.",
            result.Errors);
    }

    [Fact]
    public void Evaluate_ChangedCurrentMeanings_IsRejected()
    {
        var (decision, report, audit, english, _) =
            CreateValidInputs();

        var changedVietnamese = new List<string>
        {
            "nghĩa đã bị thay đổi"
        };

        var result = KanjiHumanReviewDryRunService.Evaluate(
            decision,
            report,
            audit,
            english,
            changedVietnamese);

        Assert.False(result.IsAccepted);
        Assert.False(result.DatabaseWritten);
        Assert.Contains(
            "Current Kanji meanings differ from reviewed source.",
            result.Errors);
    }

    [Fact]
    public void Evaluate_ValidInputs_IsDryRunAccepted()
    {
        var (decision, report, audit, english, vietnamese) =
            CreateValidInputs();

        var result = KanjiHumanReviewDryRunService.Evaluate(
            decision, report, audit, english, vietnamese);

        Assert.True(result.IsAccepted);
        Assert.False(result.DatabaseWritten);
        Assert.Equal("DryRunAccepted", result.Status);
        Assert.Empty(result.Errors);
    }

    private static (
        KanjiHumanReviewDecision Decision,
        KanjiBatchReviewReportItem Report,
        AITranslationRecord Audit,
        List<string> English,
        List<string> Vietnamese) CreateValidInputs()
    {
        var english = new List<string> { "love", "affection" };
        var vietnamese = new List<string> { "tình yêu", "tình cảm" };

        const string kanji = "愛";
        const int kanjiId = 6;

        var hash = KanjiReviewHashHelper.Compute(
            kanji, english, vietnamese);

        var decision = new KanjiHumanReviewDecision
        {
            KanjiId = kanjiId,
            Kanji = kanji,
            Decision = "Approved",
            SourceHash = hash,
            DecidedAtUtc = DateTime.UtcNow
        };

        var report = new KanjiBatchReviewReportItem
        {
            KanjiId = kanjiId,
            Kanji = kanji,
            EnglishMeanings = english,
            VietnameseMeanings = vietnamese,
            AIQualityStatus = "Approved",
            IsAIApproved = true,
            SourceHash = hash,
            AuditMatched = true,
            SaverDryRunAccepted = true,
            TransactionCheckPassed = true
        };

        var audit = new AITranslationRecord
        {
            EntityId = kanjiId,
            EntityType = "Kanji",
            TargetLanguage = "vie",
            Status = "Completed",
            ReviewStatus = "PendingReview",
            AIQualityStatus = "Approved",
            AIReviewSourceHash = hash,
            AIReviewJson = "{\"approved\":true}",
            AIReviewedAt = DateTime.UtcNow,
            TranslationJson =
                System.Text.Json.JsonSerializer.Serialize(vietnamese)
        };

        return (decision, report, audit, english, vietnamese);
    }
}
