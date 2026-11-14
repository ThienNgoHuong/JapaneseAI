using System.Data;
using System.Text.Json;
using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.TranslationWorker.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Microsoft.EntityFrameworkCore.Storage;

namespace JapaneseAI.TranslationWorker.Services;

public static class KanjiHumanReviewSaver
{
    public const string TestWriteSwitch = "ENABLE_HUMAN_REVIEW_TEST_WRITE";
    public const string TestDatabase = "japanese_ai_test_db";

    public static bool CanSaveToConfiguredDatabase(JapaneseAIDbContext db) =>
        Environment.GetEnvironmentVariable(TestWriteSwitch) == "YES" &&
        db.Database.IsNpgsql() && db.Database.GetDbConnection().Database == TestDatabase;

    public static async Task<KanjiHumanReviewWorkflowResult> SaveTestDecisionAsync(
        JapaneseAIDbContext db, KanjiHumanReviewDecision decision, KanjiBatchReviewReportItem? report,
        string reviewerName, CancellationToken cancellationToken = default)
    {
        KanjiHumanReviewWorkflowResult Reject(params string[] errors) => new()
        {
            KanjiId = decision.KanjiId, Decision = decision.Decision,
            Status = "SaveRejected", Errors = [.. errors]
        };

        if (!CanSaveToConfiguredDatabase(db))
            return Reject("Human Review writes are available only on the enabled test database.");

        var reviewer = reviewerName?.Trim();
        if (string.IsNullOrWhiteSpace(reviewer) || reviewer.Length > 100)
            return Reject("Enter a reviewer name of at most 100 characters.");

        var validation = report is null
            ? KanjiHumanReviewDecisionValidator.Validate(decision)
            : KanjiHumanReviewSourceValidator.Validate(decision, report);
        if (validation.Count != 0)
            return Reject([.. validation]);

        if (db.Database.CurrentTransaction is not null || db.ChangeTracker.Entries().Any())
            return Reject("A dedicated database context is required.");

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        try
        {
            var connection = db.Database.GetDbConnection();
            await using var command = connection.CreateCommand();
            command.Transaction = transaction.GetDbTransaction();
            command.CommandText = "SELECT current_database()";
            if (!Equals(await command.ExecuteScalarAsync(cancellationToken), TestDatabase))
                return Reject("Unexpected database target.");

            var audit = await db.Set<AITranslationRecord>().FromSqlInterpolated($"""
                SELECT * FROM "AITranslationRecords"
                WHERE "EntityType" = 'Kanji' AND "EntityId" = {decision.KanjiId} AND "TargetLanguage" = 'vie'
                FOR UPDATE
                """).SingleOrDefaultAsync(cancellationToken);
            if (audit is null || audit.ReviewStatus != "PendingReview")
                return Reject("This audit is no longer pending. Reload the review queue.");

            var evidence = KanjiAIReviewEvidenceValidator.Validate(audit, report ?? KanjiPersistedReviewReportReader.Read(audit));
            if (evidence.Count != 0)
                return Reject([.. evidence]);

            var preview = report is null
                ? await KanjiHumanReviewDatabaseWorkflow.EvaluatePersistedAsync(db, decision, cancellationToken)
                : await KanjiHumanReviewDatabaseWorkflow.EvaluateAsync(db, decision, report, cancellationToken);
            if (!preview.IsAccepted)
                return Reject([.. preview.Errors]);

            var savedAt = DateTime.UtcNow;
            var humanReviewJson = JsonSerializer.Serialize(new
            {
                ReviewerName = reviewer, RecordedAtUtc = savedAt, Decision = decision
            });
            var rows = await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE "AITranslationRecords"
                SET "ReviewStatus" = {decision.Decision},
                    "HumanReviewJson" = {humanReviewJson},
                    "UpdatedAt" = {savedAt}
                WHERE "Id" = {audit.Id} AND "ReviewStatus" = 'PendingReview'
                    AND "HumanReviewJson" IS NULL
                """, cancellationToken);
            if (rows != 1)
                return Reject("A decision has already been recorded for this audit.");
            await transaction.CommitAsync(cancellationToken);
            return new KanjiHumanReviewWorkflowResult
            {
                KanjiId = decision.KanjiId, Decision = decision.Decision, Status = "Saved",
                IsAccepted = true, DatabaseWritten = true
            };
        }
        catch (Exception ex) when (
            (ex is PostgresException or DbUpdateException or InvalidOperationException) &&
            IsConcurrentUpdate(ex))
        {
            return Reject("The review changed during saving. Reload the review queue.");
        }
        finally
        {
            db.ChangeTracker.Clear();
        }
    }

    private static bool IsConcurrentUpdate(Exception exception)
    {
        for (Exception? cause = exception; cause is not null; cause = cause.InnerException)
        {
            if (cause is PostgresException postgres &&
                postgres.SqlState is PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected)
                return true;
        }
        return false;
    }
}
