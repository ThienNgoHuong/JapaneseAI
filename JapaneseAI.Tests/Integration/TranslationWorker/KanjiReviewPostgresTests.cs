using System.Data.Common;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Context;
using JapaneseAI.TranslationWorker.Models;
using JapaneseAI.TranslationWorker.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace JapaneseAI.TranslationWorker.Tests;

[Trait("Category","Integration")]
public sealed class KanjiReviewPostgresFactAttribute : FactAttribute
{
    internal const string ConnectionSetting = "JAPANESEAI_REVIEW_TEST_CONNECTION";

    public KanjiReviewPostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ConnectionSetting)))
            Skip = $"Set {ConnectionSetting} to run the rollback-only test on japanese_ai_test_db.";
    }
}

[Trait("Category","Integration")]
public sealed class KanjiReviewPostgresTests
{
    [KanjiReviewPersistenceFact]
    public async Task RetryableSqlStatesRestartTheRollbackOnlyTransaction()
    {
        foreach (var state in new[] { PostgresErrorCodes.SerializationFailure, PostgresErrorCodes.DeadlockDetected })
        {
            var connection = new NpgsqlConnectionStringBuilder(
                Environment.GetEnvironmentVariable(KanjiReviewPostgresFactAttribute.ConnectionSetting));
            Assert.Equal("japanese_ai_test_db", connection.Database);
            var fault = new RetryableRowLockFault(state);
            var options = new DbContextOptionsBuilder<JapaneseAIDbContext>()
                .UseNpgsql(connection.ConnectionString).AddInterceptors(fault).Options;
            await using var db = new JapaneseAIDbContext(options);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var token = timeout.Token;
            await using var fixture = await PendingAuditFixture.CreateAsync(options, token);
            var kanjiId = fixture.KanjiId;
            var before = await ReadAuditAsync(db, kanjiId, token);
            var literal = await db.Kanjis.Where(k => k.Id == kanjiId).Select(k => k.Literal).SingleAsync(token);
            var (english, vietnamese) = await KanjiCurrentMeaningsReader.ReadAsync(db, kanjiId, token);
            var review = new KanjiQualityReviewRecord
            {
                KanjiId = kanjiId, Kanji = literal, EnglishMeanings = english.ToList(),
                VietnameseMeanings = vietnamese.ToList(), AIQualityStatus = "NeedsReview"
            };
            Assert.True(await new KanjiQualityReviewSaver(db).TestReviewTransactionAsync(review, token));
            Assert.Equal(2, fault.TransactionIds.Count);
            Assert.NotEqual(fault.TransactionIds[0], fault.TransactionIds[1]);
            Assert.Empty(db.ChangeTracker.Entries());
            Assert.Equal(before, await ReadAuditAsync(db, kanjiId, token));
        }
    }

    private sealed class RetryableRowLockFault(string state) : DbCommandInterceptor
    {
        public List<string> TransactionIds { get; } = [];

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            if (!command.CommandText.Contains("FOR UPDATE", StringComparison.Ordinal))
                return result;

            await using var transactionProbe = command.Connection!.CreateCommand();
            transactionProbe.Transaction = command.Transaction;
            transactionProbe.CommandText = "SELECT pg_current_xact_id()::text";
            TransactionIds.Add((string)(await transactionProbe.ExecuteScalarAsync(cancellationToken))!);
            if (TransactionIds.Count == 1)
            {
                await using var driverError = command.Connection!.CreateCommand();
                driverError.Transaction = command.Transaction;
                driverError.CommandText = state == PostgresErrorCodes.SerializationFailure
                    ? "DO $$ BEGIN RAISE EXCEPTION 'Retry test' USING ERRCODE = '40001'; END $$"
                    : "DO $$ BEGIN RAISE EXCEPTION 'Retry test' USING ERRCODE = '40P01'; END $$";
                await driverError.ExecuteNonQueryAsync(cancellationToken);
            }

            return result;
        }
    }

    [KanjiReviewPersistenceFact]
    public async Task TwoRehearsalsLeaveTheAuditUnchanged()
    {
        const string target = "japanese_ai_test_db";
        var connection = new NpgsqlConnectionStringBuilder(
            Environment.GetEnvironmentVariable(KanjiReviewPostgresFactAttribute.ConnectionSetting));
        Assert.Equal(target, connection.Database);
        var options = new DbContextOptionsBuilder<JapaneseAIDbContext>()
            .UseNpgsql(connection.ConnectionString)
            .Options;

        await using var first = new JapaneseAIDbContext(options);
        await using var second = new JapaneseAIDbContext(options);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var token = timeout.Token;
        await first.Database.OpenConnectionAsync(token);
        await second.Database.OpenConnectionAsync(token);
        Assert.Equal(target, first.Database.GetDbConnection().Database);
        Assert.Equal(target, second.Database.GetDbConnection().Database);

        await using var fixture = await PendingAuditFixture.CreateAsync(options, token);
        var kanjiId = fixture.KanjiId;
        var literal = await first.Kanjis.Where(k => k.Id == kanjiId)
            .Select(k => k.Literal).SingleAsync(token);
        var meanings = await first.KanjiMeanings.AsNoTracking()
            .Where(m => m.KanjiId == kanjiId).OrderBy(m => m.Id).ToListAsync(token);

        KanjiQualityReviewRecord Review() => new()
        {
            KanjiId = kanjiId,
            Kanji = literal,
            EnglishMeanings = meanings.Where(m => m.Language == "eng").Select(m => m.Meaning).ToList(),
            VietnameseMeanings = meanings.Where(m => m.Language == "vie").Select(m => m.Meaning).ToList(),
            AIQualityStatus = "NeedsReview",
            ReviewReason = "Rollback-only test fixture"
        };

        var before = await ReadAuditAsync(first, kanjiId, token);
        Assert.Equal("NotReviewed", before.AIQualityStatus);
        await using var blocker = new JapaneseAIDbContext(options);
        await using var lockingTransaction = await blocker.Database.BeginTransactionAsync(token);
        await blocker.Database.ExecuteSqlInterpolatedAsync($"""
            SELECT "Id" FROM "AITranslationRecords"
            WHERE "EntityType" = 'Kanji' AND "EntityId" = {kanjiId} AND "TargetLanguage" = 'vie'
            FOR UPDATE
            """, token);

        var firstPid = ((NpgsqlConnection)first.Database.GetDbConnection()).ProcessID;
        var secondPid = ((NpgsqlConnection)second.Database.GetDbConnection()).ProcessID;
        await using var probe = new NpgsqlCommand(
            "SELECT cardinality(pg_blocking_pids(@first)) > 0 AND cardinality(pg_blocking_pids(@second)) > 0",
            (NpgsqlConnection)blocker.Database.GetDbConnection(),
            (NpgsqlTransaction)lockingTransaction.GetDbTransaction());
        probe.Parameters.AddWithValue("first", firstPid);
        probe.Parameters.AddWithValue("second", secondPid);
        var attempts = Task.WhenAll(
            new KanjiQualityReviewSaver(first).TestReviewTransactionAsync(Review(), token),
            new KanjiQualityReviewSaver(second).TestReviewTransactionAsync(Review(), token));
        try
        {
            while (!Equals(await probe.ExecuteScalarAsync(token), true))
            {
                if (attempts.IsCompleted)
                    throw new InvalidOperationException("Rehearsals finished before both waited on the row lock.");

                await Task.Delay(25, token);
            }
        }
        finally
        {
            await lockingTransaction.RollbackAsync(CancellationToken.None);
        }

        var results = await attempts;
        Assert.All(results, result => Assert.True(result));
        Assert.Empty(first.ChangeTracker.Entries());
        Assert.Empty(second.ChangeTracker.Entries());
        await using var verify = new JapaneseAIDbContext(options);
        Assert.Equal(before, await ReadAuditAsync(verify, kanjiId, token));
    }

    private sealed class PendingAuditFixture(JapaneseAIDbContext db, int kanjiId) : IAsyncDisposable
    {
        public int KanjiId => kanjiId;

        public static async Task<PendingAuditFixture> CreateAsync(
            DbContextOptions<JapaneseAIDbContext> options, CancellationToken token)
        {
            var db = new JapaneseAIDbContext(options);
            try
            {
                await using var transaction = await db.Database.BeginTransactionAsync(token);
                await using var check = db.Database.GetDbConnection().CreateCommand();
                check.Transaction = transaction.GetDbTransaction();
                check.CommandText = "SELECT current_database()";
                Assert.Equal("japanese_ai_test_db", await check.ExecuteScalarAsync(token));

                var kanji = new Kanji { Literal = "R" + Guid.NewGuid().ToString("N")[..3] };
                kanji.Meanings.Add(new KanjiMeaning { Language = "eng", Meaning = "test" });
                kanji.Meanings.Add(new KanjiMeaning { Language = "vie", Meaning = "thu nghiem" });
                db.Kanjis.Add(kanji);
                await db.SaveChangesAsync(token);
                db.AITranslationRecords.Add(new AITranslationRecord
                {
                    EntityType = "Kanji", EntityId = kanji.Id, TargetLanguage = "vie",
                    Provider = "Test", Model = "Fixture", Status = "Completed",
                    TranslationJson = """["thu nghiem"]"""
                });
                await db.SaveChangesAsync(token);
                await transaction.CommitAsync(token);
                return new PendingAuditFixture(db, kanji.Id);
            }
            catch
            {
                await db.DisposeAsync();
                throw;
            }
        }

        public async ValueTask DisposeAsync()
        {
            await using (db)
            {
                await using var cleanup = await db.Database.BeginTransactionAsync();
                await db.AITranslationRecords.Where(a => a.EntityType == "Kanji" && a.EntityId == kanjiId &&
                    a.TargetLanguage == "vie").ExecuteDeleteAsync();
                await db.Kanjis.Where(k => k.Id == kanjiId).ExecuteDeleteAsync();
                await cleanup.CommitAsync();
            }
        }
    }

    private static Task<AuditSnapshot> ReadAuditAsync(
        JapaneseAIDbContext db, int kanjiId, CancellationToken token) =>
        db.AITranslationRecords.AsNoTracking()
            .Where(a => a.EntityType == "Kanji" && a.EntityId == kanjiId && a.TargetLanguage == "vie")
            .Select(a => new AuditSnapshot(a.Status, a.ReviewStatus, a.AIQualityStatus,
                a.AIReviewJson, a.AIReviewedAt, a.AIReviewSourceHash, a.UpdatedAt))
            .SingleAsync(token);

    private sealed record AuditSnapshot(string Status, string ReviewStatus, string AIQualityStatus,
        string? ReviewJson, DateTime? ReviewedAt, string? SourceHash, DateTime UpdatedAt);
}
