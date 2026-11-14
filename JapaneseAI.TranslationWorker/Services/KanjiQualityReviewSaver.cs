
using JapaneseAI.DAL;
using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.TranslationWorker.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace JapaneseAI.TranslationWorker.Services;

public sealed class KanjiQualityReviewSaver
{
    private readonly JapaneseAIDbContext _dbContext;

    public KanjiQualityReviewSaver(JapaneseAIDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<bool> SaveAsync(
        KanjiQualityReviewRecord review,
        bool dryRun = true,
        CancellationToken cancellationToken = default)
    {
        var payload = KanjiQualityReviewPayloadBuilder.Build(review);
        cancellationToken.ThrowIfCancellationRequested();

        if (!HasValidReceipt(review))
            return Task.FromResult(false);

        if (!dryRun)
        {
            Console.WriteLine(
                $"REVIEW WRITE BLOCKED: Kanji {review.KanjiId}. AI review persistence is disabled.");
            return Task.FromResult(false);
        }

        Console.WriteLine(
            $"REVIEW DRY-RUN: Kanji {review.KanjiId}, Status={payload.Status}, Hash={payload.SourceHash}");
        return Task.FromResult(true);
    }

    private static bool HasValidReceipt(KanjiQualityReviewRecord review)
    {
        // Legacy and simulated reviews can still use the rollback-only paths.
        if (review.Receipt is null || KanjiGeminiReviewReceiptValidator.MatchesRecord(review.Receipt, review))
            return true;

        Console.WriteLine($"REVIEW BLOCKED: Kanji {review.KanjiId}. Invalid Gemini receipt.");
        return false;
    }

    public async Task<bool> CheckAuditAsync(KanjiQualityReviewRecord review, CancellationToken cancellationToken = default)
    {

        ArgumentNullException.ThrowIfNull(review);

        if (review.KanjiId <= 0 ||
            string.IsNullOrWhiteSpace(review.Kanji) ||
            review.VietnameseMeanings is null ||
            review.VietnameseMeanings.Count == 0 ||
            review.VietnameseMeanings.Any(
                meaning => string.IsNullOrWhiteSpace(meaning)))
        {
            Console.WriteLine(
                $"AUDIT CHECK: Kanji {review.KanjiId} - INVALID INPUT");

            return false;
        }


        var audit = await _dbContext.Set<AITranslationRecord>()
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.EntityType == "Kanji"
                    && x.EntityId == review.KanjiId
                    && x.TargetLanguage == "vie",
                cancellationToken);

        if (audit is null)
        {
            Console.WriteLine(
                $"AUDIT CHECK: Kanji {review.KanjiId} - NOT FOUND");
            return false;
        }

        if (audit.Status != "Completed")
        {
            if (audit.AIQualityStatus != "NotReviewed")
            {
                Console.WriteLine(
                    $"AUDIT CHECK: Kanji {review.KanjiId} - " +
                    $"AI quality already processed ({audit.AIQualityStatus}).");

                return false;
            }

            if (audit.ReviewStatus != "PendingReview")
            {
                Console.WriteLine(
                    $"AUDIT CHECK: Kanji {review.KanjiId} - " +
                    $"human review status is {audit.ReviewStatus}.");

                return false;
            }

            Console.WriteLine(
                $"AUDIT CHECK: Kanji {review.KanjiId} - NOT COMPLETED");
            return false;
        }

        // R11.1: Check all audit states, including Completed audits.
        var eligibilityErrors =
            KanjiAIReviewAuditEligibilityPolicy.Validate(
                audit, review.KanjiId);

        if (eligibilityErrors.Count > 0)
        {
            Console.WriteLine(
                $"AUDIT CHECK: Kanji {review.KanjiId} - NOT ELIGIBLE");

            foreach (var error in eligibilityErrors)
                Console.WriteLine($"  {error}");

            return false;
        }
        if (!KanjiTranslationContentComparer.Matches(
                audit.TranslationJson,
                review.VietnameseMeanings))
        {
            Console.WriteLine(
                $"AUDIT CHECK: Kanji {review.KanjiId} - CONTENT MISMATCH");
            return false;
        }

                // R10.6: Re-read the current source from PostgreSQL.
        // Read-only check; no entity tracking or database writes.
        var currentKanji = await _dbContext.Kanjis
            .AsNoTracking()
            .Where(k => k.Id == review.KanjiId)
            .Select(k => k.Literal)
            .SingleOrDefaultAsync(cancellationToken);

        var currentMeanings = await _dbContext.KanjiMeanings
            .AsNoTracking()
            .Where(m => m.KanjiId == review.KanjiId &&
                        (m.Language == "eng" || m.Language == "vie"))
            .OrderBy(m => m.Id)
            .Select(m => new { m.Language, m.Meaning })
            .ToListAsync(cancellationToken);

        var freshnessErrors = KanjiReviewSourceFreshnessValidator.Validate(
            review,
            currentKanji,
            currentMeanings
                .Where(m => m.Language == "eng")
                .Select(m => m.Meaning)
                .ToList(),
            currentMeanings
                .Where(m => m.Language == "vie")
                .Select(m => m.Meaning)
                .ToList());

        if (freshnessErrors.Count > 0)
        {
            Console.WriteLine(
                $"AUDIT CHECK: Kanji {review.KanjiId} - SOURCE CHANGED");

            foreach (var error in freshnessErrors)
                Console.WriteLine($"  {error}");

            return false;
        }

        Console.WriteLine(
            $"AUDIT CHECK: Kanji {review.KanjiId} - MATCHED");

        return true;
    }


    private async Task<AITranslationRecord?> FindAuditForUpdateAsync(KanjiQualityReviewRecord review,  CancellationToken cancellationToken)
    {

        var audit = await _dbContext.Set<AITranslationRecord>()
            .FromSqlInterpolated($"""
        SELECT *
        FROM "AITranslationRecords"
        WHERE "EntityType" = {"Kanji"}
          AND "EntityId" = {review.KanjiId}
          AND "TargetLanguage" = {"vie"}
        FOR UPDATE
        """)
            .SingleOrDefaultAsync(cancellationToken);


        if (audit is null)
        {
            Console.WriteLine(
                $"REVIEW UPDATE BLOCKED: Kanji {review.KanjiId} " +
                "- audit not found.");

            return null;
        }

        if (audit.Status != "Completed")
        {
            Console.WriteLine(
                $"REVIEW UPDATE BLOCKED: Kanji {review.KanjiId} " +
                "- translation is not completed.");

            return null;
        }

        if (audit.AIQualityStatus != "NotReviewed")
        {
            Console.WriteLine(
                $"REVIEW UPDATE BLOCKED: Kanji {review.KanjiId} " +
                $"- AI quality already processed ({audit.AIQualityStatus}).");

            return null;
        }


        if (audit.ReviewStatus != "PendingReview")
        {
            Console.WriteLine(
                $"REVIEW UPDATE BLOCKED: Kanji {review.KanjiId} " +
                $"- human review status is {audit.ReviewStatus}.");

            return null;
        }



        if (!KanjiTranslationContentComparer.Matches(
                audit.TranslationJson,
                review.VietnameseMeanings))
        {
            Console.WriteLine(
                $"REVIEW UPDATE BLOCKED: Kanji {review.KanjiId} " +
                "- translation content changed.");

            return null;
        }

        var sourceKanji = await _dbContext.Kanjis
            .AsNoTracking()
            .Where(k => k.Id == review.KanjiId)
            .Select(k => new
            {
                k.Literal,
                EnglishMeanings = k.Meanings
                    .Where(m => m.Language == "eng")
                    .OrderBy(m => m.Id)
                    .Select(m => m.Meaning)
                    .ToList()
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (sourceKanji is null ||
            sourceKanji.EnglishMeanings.Count == 0)
        {
            Console.WriteLine(
                $"REVIEW UPDATE BLOCKED: Kanji {review.KanjiId} " +
                "- source Kanji or English meanings not found.");

            return null;
        }

        var databaseHash = KanjiReviewHashHelper.Compute(
            sourceKanji.Literal,
            sourceKanji.EnglishMeanings,
            review.VietnameseMeanings);

        var reviewedHash = KanjiReviewHashHelper.Compute(
            review.Kanji,
            review.EnglishMeanings,
            review.VietnameseMeanings);

        if (!string.Equals(
                databaseHash,
                reviewedHash,
                StringComparison.Ordinal))
        {
            Console.WriteLine(
                $"REVIEW UPDATE BLOCKED: Kanji {review.KanjiId} " +
                "- source Kanji or English meanings changed.");

            return null;
        }


        // R11.2: Verify live Vietnamese meanings before update.
        // This method runs within the caller's transaction.
        var currentVietnamese = await _dbContext.KanjiMeanings
            .AsNoTracking()
            .Where(m => m.KanjiId == review.KanjiId &&
                        m.Language == "vie")
            .OrderBy(m => m.Id)
            .Select(m => m.Meaning)
            .ToListAsync(cancellationToken);

        var freshnessErrors =
            KanjiReviewSourceFreshnessValidator.Validate(
                review,
                sourceKanji.Literal,
                sourceKanji.EnglishMeanings,
                currentVietnamese);

        if (freshnessErrors.Count > 0)
        {
            Console.WriteLine(
                $"REVIEW UPDATE BLOCKED: Kanji {review.KanjiId} " +
                "- current source has changed.");

            foreach (var error in freshnessErrors)
                Console.WriteLine($"  {error}");

            return null;
        }
        if (!HasValidReceipt(review))
            return null;

        return audit;
    }



    private async Task<bool> PrepareReviewUpdateAsync(
        KanjiQualityReviewRecord review,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var transaction =
                await _dbContext.Database.BeginTransactionAsync(
                    System.Data.IsolationLevel.Serializable,
                    cancellationToken);

            var audit = await FindAuditForUpdateAsync(
                review,
                cancellationToken);

            if (audit is null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return false;
            }

            var payload = KanjiQualityReviewPayloadBuilder.Build(review);

            audit.AIQualityStatus = payload.Status;
            audit.AIReviewJson = payload.ReviewJson;
            audit.AIReviewedAt = payload.ReviewedAt;
            audit.AIReviewSourceHash = payload.SourceHash;

            Console.WriteLine(
                $"REVIEW UPDATE PREPARED: Kanji {review.KanjiId}, " +
                $"Status={audit.AIQualityStatus}, " +
                $"Hash={audit.AIReviewSourceHash}");

            Console.WriteLine(
                $"REVIEW TRANSACTION CHECK PASSED: " +
                $"Kanji {review.KanjiId}, AuditId={audit.Id}");

            await transaction.RollbackAsync(cancellationToken);

            return true;
        }
        finally
        {
            // Rollback does not restore tracked entity values.
            // Clear tracking even when validation or database operations fail.
            _dbContext.ChangeTracker.Clear();
        }
    }



    public async Task<bool> TestReviewTransactionAsync(KanjiQualityReviewRecord review, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(review);

        if (review.KanjiId <= 0 ||
            string.IsNullOrWhiteSpace(review.Kanji) ||
            review.VietnameseMeanings is null ||
            review.VietnameseMeanings.Count == 0 ||
            review.VietnameseMeanings.Any(
                meaning => string.IsNullOrWhiteSpace(meaning)))
        {
            Console.WriteLine("REVIEW TRANSACTION TEST: INVALID INPUT");
            return false;
        }

        return await RunReviewTransactionAsync(
            review, PrepareReviewUpdateAsync, cancellationToken);
    }

    private static async Task<bool> RunReviewTransactionAsync(
        KanjiQualityReviewRecord review,
        Func<KanjiQualityReviewRecord, CancellationToken, Task<bool>> operation,
        CancellationToken cancellationToken)
    {
        const int maxAttempts = 3;
        for (var attempt = 1; ; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                return await operation(review, cancellationToken);
            }
            catch (Exception ex) when (GetRetryablePostgresError(ex) is not null)
            {
                var sqlState = GetRetryablePostgresError(ex)!.SqlState;
                Console.WriteLine(
                    $"REVIEW TRANSACTION CHECK: Kanji {review.KanjiId}, SQLSTATE={sqlState}, attempt {attempt}/{maxAttempts}.");

                cancellationToken.ThrowIfCancellationRequested();
                if (attempt == maxAttempts)
                    return false;

                await Task.Delay(TimeSpan.FromMilliseconds(50 * attempt), cancellationToken);
            }
        }
    }



    private static PostgresException? GetRetryablePostgresError(Exception exception)
    {
        for (Exception? cause = exception; cause is not null; cause = cause.InnerException)
        {
            if (cause is PostgresException postgres &&
                postgres.SqlState is PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected)
                return postgres;
        }

        return null;
    }

    internal const string TestDatabase = "japanese_ai_test_db";
    internal const string TestWriteSwitch = "ENABLE_AI_REVIEW_TEST_WRITE";

    internal async Task<bool> SaveTestReviewAsync(
        KanjiQualityReviewRecord review, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(review);
        if (Environment.GetEnvironmentVariable(TestWriteSwitch) != "YES" ||
            !KanjiGeminiReviewReceiptValidator.MatchesRecord(review.Receipt, review) ||
            !_dbContext.Database.IsNpgsql())
            return false;

        var connection = _dbContext.Database.GetDbConnection();
        if (!string.Equals(connection.Database, TestDatabase, StringComparison.Ordinal))
            return false;

        // Use a dedicated context so SaveChanges cannot flush unrelated work.
        if (_dbContext.ChangeTracker.Entries().Any() || _dbContext.Database.CurrentTransaction is not null)
            return false;

        await _dbContext.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT current_database()";
            var database = await command.ExecuteScalarAsync(cancellationToken);
            if (database is not string name || !string.Equals(name, TestDatabase, StringComparison.Ordinal))
                return false;

            return await RunReviewTransactionAsync(review, CommitReviewUpdateAsync, cancellationToken);
        }
        finally
        {
            await _dbContext.Database.CloseConnectionAsync();
        }
    }

    private async Task<bool> CommitReviewUpdateAsync(
        KanjiQualityReviewRecord review, CancellationToken cancellationToken)
    {
        try
        {
            await using var transaction = await _dbContext.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable, cancellationToken);
            var audit = await FindAuditForUpdateAsync(review, cancellationToken);
            if (audit is null || !KanjiGeminiReviewReceiptValidator.MatchesRecord(review.Receipt, review))
                return false;

            var payload = KanjiQualityReviewPayloadBuilder.Build(review);
            audit.AIQualityStatus = payload.Status;
            audit.AIReviewJson = payload.ReviewJson;
            audit.AIReviewedAt = payload.ReviewedAt;
            audit.AIReviewSourceHash = payload.SourceHash;
            audit.UpdatedAt = DateTime.UtcNow;

            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return true;
        }
        finally
        {
            _dbContext.ChangeTracker.Clear();
        }
    }
}
