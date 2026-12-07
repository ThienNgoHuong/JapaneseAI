
using System;
using System.Collections.Generic;
using System.Text.Json;
using JapaneseAI.DAL.Entities;
using JapaneseAI.TranslationWorker.Models;
using JapaneseAI.TranslationWorker.Services;
using Xunit;

[Trait("Category","Unit")]
public sealed class KanjiHumanReviewSafetyR124Tests
{

    [Fact]
    public void MissingAudit_IsRejected()
    {
        var data = CreateValidData();

        var result = KanjiHumanReviewDryRunService.Evaluate(
            data.Decision,
            data.Report,
            null,
            data.English,
            data.Vietnamese);

        AssertRejected(result);
        Assert.Contains("Audit record is missing.", result.Errors);
    }


    [Fact]
    public void NotReviewedAudit_IsRejected()
    {
        var data = CreateValidData();
        data.Audit.AIQualityStatus = "NotReviewed";

        var result = Evaluate(data);

        AssertRejected(result);
        Assert.Contains(
            "Audit has no persisted eligible AI review.",
            result.Errors);
    }

    [Fact]
    public void MissingPersistedAIReviewEvidence_IsRejected()
    {
        var data = CreateValidData();
        data.Audit.AIReviewJson = null;
        data.Audit.AIReviewedAt = null;

        var result = Evaluate(data);

        AssertRejected(result);
        Assert.Contains(
            "Persisted AI review evidence is incomplete.",
            result.Errors);
    }

    [Fact]
    public void AuditSourceHashMismatch_IsRejected()
    {
        var data = CreateValidData();
        data.Audit.AIReviewSourceHash = new string('a', 64);

        var result = Evaluate(data);

        AssertRejected(result);
        Assert.Contains(
            "Audit AI review source hash does not match.",
            result.Errors);
    }

    [Fact]
    public void CurrentMeaningsChanged_IsRejected()
    {
        var data = CreateValidData();

        var changedVietnamese = new List<string>
        {
            "nghĩa đã thay đổi"
        };

        var result = KanjiHumanReviewDryRunService.Evaluate(
            data.Decision,
            data.Report,
            data.Audit,
            data.English,
            changedVietnamese);

        AssertRejected(result);
        Assert.Contains(
            "Current Kanji meanings differ from reviewed source.",
            result.Errors);
    }

    [Fact]
    public void AuditTranslationChanged_IsRejected()
    {
        var data = CreateValidData();

        data.Audit.TranslationJson =
            JsonSerializer.Serialize(new[]
            {
                "nghĩa không khớp"
            });

        var result = Evaluate(data);

        AssertRejected(result);
        Assert.Contains(
            "Audit translation meanings differ from report.",
            result.Errors);
    }

    private static KanjiHumanReviewDryRunResult Evaluate(
    TestData data)
    {
        return KanjiHumanReviewDryRunService.Evaluate(
            data.Decision,
            data.Report,
            data.Audit,
            data.English,
            data.Vietnamese);
    }

    private static void AssertRejected(
        KanjiHumanReviewDryRunResult result)
    {
        Assert.False(result.IsAccepted);
        Assert.False(result.DatabaseWritten);
        Assert.Equal("DryRunRejected", result.Status);
        Assert.NotEmpty(result.Errors);
    }

    private static TestData CreateValidData()
    {
        const int kanjiId = 6;
        const string kanji = "愛";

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

        var hash = KanjiReviewHashHelper.Compute(
            kanji,
            english,
            vietnamese);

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
            TranslationJson = JsonSerializer.Serialize(vietnamese)
        };

        return new TestData(
            decision,
            report,
            audit,
            english,
            vietnamese);
    }

    private sealed record TestData(
        KanjiHumanReviewDecision Decision,
        KanjiBatchReviewReportItem Report,
        AITranslationRecord Audit,
        List<string> English,
        List<string> Vietnamese);
}
