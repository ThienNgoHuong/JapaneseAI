using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.TranslationWorker.Models;
using JapaneseAI.TranslationWorker.Services;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace JapaneseAI.TranslationWorker.Tests;
[Trait("Category", "Integration")]
public sealed class KanjiReviewPersistenceFactAttribute : FactAttribute
{
    public KanjiReviewPersistenceFactAttribute()
    {
        if (Environment.GetEnvironmentVariable(KanjiQualityReviewSaver.TestWriteSwitch) != "YES" || string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(KanjiReviewPostgresFactAttribute.ConnectionSetting)))
            Skip = "The PostgreSQL commit fixture requires explicit test-write configuration.";
    }
}

[Trait("Category", "Integration")]
public sealed class KanjiReviewPersistenceTests
{
    [KanjiReviewPersistenceFact]
    public async Task CommitReviewOnceAndPreserveHumanStatusAndMeanings()
    {
        var connection = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable(KanjiReviewPostgresFactAttribute.ConnectionSetting));
        Assert.Equal(KanjiQualityReviewSaver.TestDatabase, connection.Database);
        var options = new DbContextOptionsBuilder<JapaneseAIDbContext>().UseNpgsql(connection.ConnectionString).Options;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var token = timeout.Token;
        await using var fixture = new JapaneseAIDbContext(options);
        await fixture.Database.OpenConnectionAsync(token);
        await using var checkDatabase = fixture.Database.GetDbConnection().CreateCommand();
        checkDatabase.CommandText = "SELECT current_database()";
        Assert.Equal(KanjiQualityReviewSaver.TestDatabase, await checkDatabase.ExecuteScalarAsync(token));
        var kanji = new Kanji
        {
            Literal = "T" + Guid.NewGuid().ToString("N")[..3]
        };
        var english = new List<string>
        {
            "love"
        };
        var vietnamese = new List<string>
        {
            "tình yêu"
        };
        var audit = new AITranslationRecord
        {
            EntityType = "Kanji",
            TargetLanguage = "vie",
            Status = "Completed",
            Provider = "CommitFixture",
            Model = "fixture",
            TranslationJson = JsonSerializer.Serialize(vietnamese)
        };
        await using (var setup = await fixture.Database.BeginTransactionAsync(token))
        {
            fixture.Kanjis.Add(kanji);
            fixture.KanjiMeanings.AddRange(new KanjiMeaning { Kanji = kanji, Language = "eng", Meaning = english[0] }, new KanjiMeaning { Kanji = kanji, Language = "vie", Meaning = vietnamese[0] });
            await fixture.SaveChangesAsync(token);
            audit.EntityId = kanji.Id;
            fixture.AITranslationRecords.Add(audit);
            await fixture.SaveChangesAsync(token);
            await setup.CommitAsync(token);
        }

        fixture.ChangeTracker.Clear();
        try
        {
            await using var db = new JapaneseAIDbContext(options);
            var enrichment = new KanjiTranslationResult
            {
                KanjiId = kanji.Id,
                Model = "fixture",
                VietnameseMeanings = ["Do not replace the existing meaning"],
                OnReadings = ["アイ", " アイ "],
                SinoVietnameseReadings = ["ái"],
                JlptLevel = 3
            };
            var translationSaver = new KanjiTranslationSaver(db);
            Assert.True(await translationSaver.SaveAsync(enrichment, dryRun: true, token));
            Assert.False(await fixture.KanjiReadings.AnyAsync(r => r.KanjiId == kanji.Id, token));
            Assert.True(await translationSaver.SaveAsync(enrichment, dryRun: false, token));
            enrichment.OnReadings = ["イ"];
            enrichment.JlptLevel = 1;
            Assert.False(await translationSaver.SaveAsync(enrichment, dryRun: false, token));
            var stored = await fixture.Kanjis.AsNoTracking().Include(k => k.Readings).SingleAsync(k => k.Id == kanji.Id, token);
            Assert.Equal(3, stored.JlptLevel);
            Assert.Equal(2, stored.Readings.Count);
            Assert.Contains(stored.Readings, r => r.Type == "On" && r.Reading == "アイ");
            Assert.Contains(stored.Readings, r => r.Type == "SinoVietnamese" && r.Reading == "ái");
            var saver = new KanjiQualityReviewSaver(db);
            using var client = new HttpClient(new ReviewHandler(kanji.Id));
            var reviewer = new KanjiTranslationReviewer(client, "local-test-key", "fixture");
            var receipt = await reviewer.ReviewWithReceiptAsync(kanji.Id, kanji.Literal, english, vietnamese, token);
            KanjiQualityReviewRecord Record(KanjiGeminiReviewReceipt? proof, string reason) => new()
            {
                KanjiId = kanji.Id,
                Kanji = kanji.Literal,
                EnglishMeanings = english,
                VietnameseMeanings = vietnamese,
                AIQualityStatus = "Approved",
                IsAIApproved = true,
                ReviewReason = reason,
                Receipt = proof
            };
            Assert.False(await saver.SaveTestReviewAsync(Record(null, "Fixture review"), token));
            Assert.False(await saver.SaveTestReviewAsync(Record(receipt, "Changed result"), token));
            var valid = Record(receipt, "Fixture review");
            Assert.True(await saver.SaveTestReviewAsync(valid, token));
            var saved = await fixture.AITranslationRecords.AsNoTracking().SingleAsync(a => a.Id == audit.Id, token);
            Assert.Equal("Approved", saved.AIQualityStatus);
            Assert.Equal(receipt.SourceHash, saved.AIReviewSourceHash);
            Assert.NotNull(saved.AIReviewedAt);
            Assert.NotNull(saved.AIReviewJson);
            Assert.Equal(audit.Status, saved.Status);
            Assert.Equal("PendingReview", saved.ReviewStatus);
            Assert.Equal(audit.TranslationJson, saved.TranslationJson);
            Assert.False(await saver.SaveTestReviewAsync(valid, token));
            var replay = await fixture.AITranslationRecords.AsNoTracking().SingleAsync(a => a.Id == audit.Id, token);
            Assert.Equal(saved.UpdatedAt, replay.UpdatedAt);
            Assert.Equal(saved.AIReviewJson, replay.AIReviewJson);
            var meanings = await KanjiCurrentMeaningsReader.ReadAsync(fixture, kanji.Id, token);
            Assert.Equal(english, meanings.English);
            Assert.Equal(vietnamese, meanings.Vietnamese);
            if (KanjiHumanReviewSaver.CanSaveToConfiguredDatabase(db))
            {
                var report = new KanjiBatchReviewReportItem
                {
                    KanjiId = kanji.Id,
                    Kanji = kanji.Literal,
                    EnglishMeanings = english,
                    VietnameseMeanings = vietnamese,
                    IsAIApproved = true,
                    AIQualityStatus = "Approved",
                    ReviewReason = "Fixture review",
                    SourceHash = saved.AIReviewSourceHash!,
                    AuditMatched = true,
                    SaverDryRunAccepted = true,
                    TransactionCheckPassed = true
                };
                var decision = new KanjiHumanReviewDecision
                {
                    KanjiId = kanji.Id,
                    Kanji = kanji.Literal,
                    Decision = "NeedsCorrection",
                    SourceHash = report.SourceHash,
                    ReviewerNote = "Check an alternate meaning.",
                    CorrectedMeanings = ["tình cảm"]
                };
                var meaning = fixture.KanjiMeanings.Where(m => m.KanjiId == kanji.Id && m.Language == "vie");
                await meaning.ExecuteUpdateAsync(update => update.SetProperty(m => m.Meaning, "Changed"), token);
                var stale = await KanjiHumanReviewSaver.SaveTestDecisionAsync(db, decision, report, "Local reviewer", token);
                Assert.False(stale.DatabaseWritten);
                Assert.Contains("Current Kanji meanings differ from reviewed source.", stale.Errors);
                await meaning.ExecuteUpdateAsync(update => update.SetProperty(m => m.Meaning, vietnamese[0]), token);
                var flaggedRecord = new KanjiQualityReviewRecord
                {
                    KanjiId = kanji.Id,
                    Kanji = kanji.Literal,
                    EnglishMeanings = english,
                    VietnameseMeanings = vietnamese,
                    AIQualityStatus = "NeedsReview",
                    ReviewReason = "Fixture review",
                    QualityWarnings = ["Verify the Vietnamese meaning."]
                };
                var flaggedPayload = KanjiQualityReviewPayloadBuilder.Build(flaggedRecord);
                await fixture.AITranslationRecords.Where(a => a.Id == audit.Id).ExecuteUpdateAsync(update => update.SetProperty(a => a.AIQualityStatus, flaggedPayload.Status).SetProperty(a => a.AIReviewJson, flaggedPayload.ReviewJson), token);
                var preview = await KanjiHumanReviewDatabaseWorkflow.EvaluatePersistedAsync(db, decision, token);
                Assert.True(preview.IsAccepted);
                Assert.False(preview.DatabaseWritten);
                await using var other = new JapaneseAIDbContext(options);
                var submissions = await Task.WhenAll(KanjiHumanReviewSaver.SaveTestDecisionAsync(db, decision, null, "Local reviewer", token), KanjiHumanReviewSaver.SaveTestDecisionAsync(other, decision, null, "Local reviewer", token));
                Assert.Single(submissions, result => result.DatabaseWritten);
                Assert.Single(submissions, result => !result.DatabaseWritten);
                var final = await fixture.AITranslationRecords.AsNoTracking().SingleAsync(a => a.Id == audit.Id, token);
                Assert.Equal("NeedsCorrection", final.ReviewStatus);
                Assert.Equal(flaggedPayload.ReviewJson, final.AIReviewJson);
                Assert.Equal(saved.TranslationJson, final.TranslationJson);
                var current = await KanjiCurrentMeaningsReader.ReadAsync(fixture, kanji.Id, token);
                Assert.Equal(vietnamese, current.Vietnamese);
                await using var evidence = fixture.Database.GetDbConnection().CreateCommand();
                evidence.CommandText = """SELECT "HumanReviewJson" FROM "AITranslationRecords" WHERE "Id" = @id""";
                evidence.Parameters.Add(new NpgsqlParameter("id", audit.Id));
                using var recorded = JsonDocument.Parse(Assert.IsType<string>(await evidence.ExecuteScalarAsync(token)));
                Assert.Equal("Local reviewer", recorded.RootElement.GetProperty("ReviewerName").GetString());
                Assert.Equal("NeedsCorrection", recorded.RootElement.GetProperty("Decision").GetProperty("Decision").GetString());
            }
        }
        finally
        {
            await using var cleanup = await fixture.Database.BeginTransactionAsync();
            await fixture.AITranslationRecords.Where(a => a.Id == audit.Id).ExecuteDeleteAsync();
            await fixture.Kanjis.Where(k => k.Id == kanji.Id).ExecuteDeleteAsync();
            await cleanup.CommitAsync();
        }
    }

    private sealed class ReviewHandler(int kanjiId) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var text = JsonSerializer.Serialize(new
            {
                KanjiId = kanjiId,
                IsApproved = true,
                Reason = "Fixture review",
                SuggestedMeanings = Array.Empty<string>()
            });
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { candidates = new[] { new { content = new { parts = new[] { new { text } } } } } }) });
        }
    }
}
