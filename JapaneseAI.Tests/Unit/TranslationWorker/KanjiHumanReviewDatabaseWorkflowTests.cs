
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.TranslationWorker.Models;
using JapaneseAI.TranslationWorker.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

[Trait("Category","Unit")]
public sealed class KanjiHumanReviewDatabaseWorkflowTests
{
    [Fact]
    public async Task MissingDecision_IsRejected()
    {
        using var db = CreateDb();

        var result =
            await KanjiHumanReviewDatabaseWorkflow.EvaluateAsync(
                db, null, null);

        AssertRejected(result);
    }

    [Fact]
    public async Task MissingReport_IsRejected()
    {
        using var db = CreateDb();
        var data = CreateValidData();

        var result =
            await KanjiHumanReviewDatabaseWorkflow.EvaluateAsync(
                db, data.Decision, null);

        AssertRejected(result);
    }

    [Fact]
    public async Task MissingKanji_IsRejected()
    {
        using var db = CreateDb();
        var data = CreateValidData();

        var result =
            await KanjiHumanReviewDatabaseWorkflow.EvaluateAsync(
                db, data.Decision, data.Report);

        AssertRejected(result);

        Assert.Contains(
            "Current Kanji does not exist.",
            result.Errors);
    }

    [Fact]
    public async Task ChangedKanjiLiteral_IsRejected()
    {
        using var db = CreateDb();
        var data = CreateValidData();

        db.Kanjis.Add(new Kanji
        {
            Id = 6,
            Literal = "亜"
        });

        await db.SaveChangesAsync();

        var result =
            await KanjiHumanReviewDatabaseWorkflow.EvaluateAsync(
                db, data.Decision, data.Report);

        AssertRejected(result);

        Assert.Contains(
            "Current Kanji literal differs from reviewed source.",
            result.Errors);
    }

    [Fact]
    public async Task MissingAudit_IsRejected()
    {
        using var db = CreateDb();
        var data = CreateValidData();

        db.Kanjis.Add(new Kanji
        {
            Id = 6,
            Literal = "愛"
        });

        await db.SaveChangesAsync();

        var result =
            await KanjiHumanReviewDatabaseWorkflow.EvaluateAsync(
                db, data.Decision, data.Report);

        AssertRejected(result);

        Assert.Contains(
            "Audit record is missing.",
            result.Errors);
    }

    [Fact]
    public async Task NotReviewedAudit_IsRejected()
    {
        using var db = CreateDb();
        var data = CreateValidData();

        await SeedAsync(db, data);

        var audit = await db.AITranslationRecords.SingleAsync();
        audit.AIQualityStatus = "NotReviewed";

        await db.SaveChangesAsync();

        var result =
            await KanjiHumanReviewDatabaseWorkflow.EvaluateAsync(
                db, data.Decision, data.Report);

        AssertRejected(result);

        Assert.Contains(
            "Audit has no persisted eligible AI review.",
            result.Errors);
    }

    [Fact]
    public async Task ChangedCurrentMeanings_IsRejected()
    {
        using var db = CreateDb();
        var data = CreateValidData();

        await SeedAsync(db, data);

        var meaning = await db.KanjiMeanings
            .SingleAsync(x => x.Language == "vie");

        meaning.Meaning = "nghĩa đã thay đổi";

        await db.SaveChangesAsync();

        var result =
            await KanjiHumanReviewDatabaseWorkflow.EvaluateAsync(
                db, data.Decision, data.Report);

        AssertRejected(result);

        Assert.Contains(
            "Current Kanji meanings differ from reviewed source.",
            result.Errors);
    }

    [Fact]
    public async Task ValidDatabaseSnapshot_IsDryRunAccepted()
    {
        using var db = CreateDb();
        var data = CreateValidData();

        await SeedAsync(db, data);

        var result =
            await KanjiHumanReviewDatabaseWorkflow.EvaluateAsync(
                db, data.Decision, data.Report);

        Assert.True(result.IsAccepted);
        Assert.False(result.DatabaseWritten);
        Assert.Equal("DryRunAccepted", result.Status);
        Assert.Empty(result.Errors);
    }

    private static JapaneseAIDbContext CreateDb()
    {
        var options =
            new DbContextOptionsBuilder<JapaneseAIDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

        return new JapaneseAIDbContext(options);
    }

    private static async Task SeedAsync(
        JapaneseAIDbContext db,
        TestData data)
    {
        db.Kanjis.Add(new Kanji
        {
            Id = 6,
            Literal = "愛"
        });

        db.KanjiMeanings.AddRange(
            new KanjiMeaning
            {
                KanjiId = 6,
                Language = "eng",
                Meaning = "love"
            },
            new KanjiMeaning
            {
                KanjiId = 6,
                Language = "vie",
                Meaning = "tình yêu"
            });

        db.AITranslationRecords.Add(data.Audit);

        await db.SaveChangesAsync();
    }

    private static void AssertRejected(
        KanjiHumanReviewWorkflowResult result)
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

        var english = new List<string> { "love" };
        var vietnamese = new List<string> { "tình yêu" };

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
            Provider = "Test",
            Model = "Test",
            Status = "Completed",
            ReviewStatus = "PendingReview",
            AIQualityStatus = "Approved",
            AIReviewSourceHash = hash,
            AIReviewJson = "{\"approved\":true}",
            AIReviewedAt = DateTime.UtcNow,
            TranslationJson = JsonSerializer.Serialize(vietnamese),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        return new TestData(decision, report, audit);
    }

    private sealed record TestData(
        KanjiHumanReviewDecision Decision,
        KanjiBatchReviewReportItem Report,
        AITranslationRecord Audit);
}
