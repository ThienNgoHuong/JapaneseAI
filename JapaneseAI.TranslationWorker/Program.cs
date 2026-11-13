using System.Text.Json;
using JapaneseAI.DAL.Context;
using JapaneseAI.TranslationWorker.Models;
using JapaneseAI.TranslationWorker.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

var configuration = new ConfigurationBuilder()
    .AddJsonFile("appsettings.json", optional: true)
    .AddEnvironmentVariables()
    .Build();

var connectionString = configuration.GetConnectionString("DefaultConnection");
var apiKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
if (string.IsNullOrWhiteSpace(apiKey))
{
    Console.WriteLine("ERROR: GEMINI_API_KEY is missing.");
    return;
}


var maxAIReviewWrites = 1;

var maxAIReviewWritesText =
    Environment.GetEnvironmentVariable("MAX_AI_REVIEW_WRITES");

var attemptedAIReviewWrites = 0;
var successfulAIReviewWrites = 0;

bool CanAttemptAIReviewWrite()
{
    return attemptedAIReviewWrites < maxAIReviewWrites;
}

void RecordAIReviewWriteAttempt(bool succeeded)
{
    attemptedAIReviewWrites++;

    if (succeeded)
    {
        successfulAIReviewWrites++;
    }
}




async Task<bool> SaveAIReviewWithLimitAsync(
    KanjiQualityReviewSaver saver,
    KanjiQualityReviewRecord review,
    bool dryRun = true,
    CancellationToken cancellationToken = default)
{
    if (!dryRun)
    {
        if (!CanAttemptAIReviewWrite())
        {
            Console.WriteLine(
                $"AI REVIEW WRITE LIMIT REACHED: " +
                $"{attemptedAIReviewWrites}/{maxAIReviewWrites}");

            return false;
        }

        // Reserve the attempt before calling the database saver.
        attemptedAIReviewWrites++;
    }

    try
    {
        var saved = await saver.SaveAsync(
            review,
            dryRun: dryRun,
            cancellationToken: cancellationToken);

        if (saved && !dryRun)
        {
            successfulAIReviewWrites++;
        }

        return saved;
    }
    catch (Exception ex)
    {
        Console.WriteLine(
            $"AI REVIEW SAVE ERROR: Kanji {review.KanjiId}, " +
            $"{ex.Message}");

        return false;
    }
}





if (!string.IsNullOrWhiteSpace(maxAIReviewWritesText))
{
    if (!int.TryParse(maxAIReviewWritesText, out maxAIReviewWrites)
        || maxAIReviewWrites < 1
        || maxAIReviewWrites > 10)
    {
        Console.WriteLine(
            "ERROR: MAX_AI_REVIEW_WRITES must be between 1 and 10.");

        return;
    }
}

Console.WriteLine(
    $"Maximum AI review writes: {maxAIReviewWrites}");

var model = Environment.GetEnvironmentVariable("GEMINI_MODEL") ?? "gemini-3.5-flash-lite";
var enableDbWrite = Environment.GetEnvironmentVariable("ENABLE_DB_WRITE") == "YES";
var enableBatchSave =
    Environment.GetEnvironmentVariable("ENABLE_BATCH_SAVE") == "YES";

var maxDbWrites = 10;

var maxDbWritesSetting =
    Environment.GetEnvironmentVariable("MAX_DB_WRITES");


var testReviewer =
    Environment.GetEnvironmentVariable("TEST_AI_REVIEWER") == "YES";


var enableBatchReview =
    Environment.GetEnvironmentVariable("ENABLE_BATCH_REVIEW") == "YES";

Console.WriteLine(
    $"Batch AI review: {(enableBatchReview ? "ENABLED" : "DISABLED")}");

if (enableBatchReview && enableDbWrite)
{
    Console.WriteLine(
        "ERROR: Batch AI review testing requires DRY-RUN mode.");

    return;
}



if (Environment.GetEnvironmentVariable("TEST_AI_REVIEW_WRITE_LIMIT") == "YES")
{
    Console.WriteLine("========== AI REVIEW WRITE LIMIT TEST ==========");

    // Test 1: Successful attempt
    var firstAllowed = CanAttemptAIReviewWrite();

    if (firstAllowed)
    {
        RecordAIReviewWriteAttempt(succeeded: true);
    }

    var secondBlocked = !CanAttemptAIReviewWrite();

    Console.WriteLine(
        $"Successful attempt limit: " +
        $"{(firstAllowed && secondBlocked ? "PASS" : "FAIL")}");

    // Reset counters for the failure scenario.
    attemptedAIReviewWrites = 0;
    successfulAIReviewWrites = 0;

    // Test 2: Failed attempt must still consume the limit.
    var failedAttemptAllowed = CanAttemptAIReviewWrite();

    if (failedAttemptAllowed)
    {
        RecordAIReviewWriteAttempt(succeeded: false);
    }

    var blockedAfterFailure = !CanAttemptAIReviewWrite();

    var failureCountCorrect =
        attemptedAIReviewWrites == 1 &&
        successfulAIReviewWrites == 0;

    Console.WriteLine(
        $"Failed attempt consumes limit: " +
        $"{(failedAttemptAllowed && blockedAfterFailure && failureCountCorrect ? "PASS" : "FAIL")}");

    Console.WriteLine($"Attempted writes: {attemptedAIReviewWrites}");
    Console.WriteLine($"Successful writes: {successfulAIReviewWrites}");

    var allPassed =
        firstAllowed &&
        secondBlocked &&
        failedAttemptAllowed &&
        blockedAfterFailure &&
        failureCountCorrect;

    Console.WriteLine(
        $"Overall result: {(allPassed ? "PASS" : "FAIL")}");

    Console.WriteLine("================================================");

    return;
}



if (testReviewer)
{
    Console.WriteLine("========== AI REVIEWER TEST ==========");

    using var reviewerHttpClient = new HttpClient
    {
        Timeout = TimeSpan.FromSeconds(120)
    };

    var reviewer = new KanjiTranslationReviewer(
        reviewerHttpClient,
        apiKey,
        model
    );

    var review = await reviewer.ReviewAsync(
        kanjiId: 10,
        kanji: "葵",
        englishMeanings: "hollyhock",
        vietnameseMeanings: new List<string>
        {
            "cây thừng quỳ"
        }
    );

    Console.WriteLine($"Kanji ID: {review.KanjiId}");
    Console.WriteLine($"Approved: {review.IsApproved}");
    Console.WriteLine($"Reason: {review.Reason}");

    Console.WriteLine(
        $"Suggested meanings: {string.Join("; ", review.SuggestedMeanings)}");


    var qualityValidator = new KanjiTranslationQualityValidator();

    var qualityWarnings = qualityValidator.Validate(
        englishMeanings: "hollyhock",
        vietnameseMeanings: new List<string>
        {
        "cây thừng quỳ"
        },
        review: review
    );

    Console.WriteLine();
    Console.WriteLine("========== QUALITY VALIDATOR ==========");

    if (qualityWarnings.Count == 0)
    {
        Console.WriteLine("Quality warnings: 0");
        Console.WriteLine("Result: NO WARNINGS");
    }
    else
    {
        Console.WriteLine($"Quality warnings: {qualityWarnings.Count}");
        Console.WriteLine("Result: NEEDS REVIEW");

        foreach (var warning in qualityWarnings)
        {
            Console.WriteLine($"WARNING: {warning}");
        }
    }

    Console.WriteLine("======================================");


    Console.WriteLine("======================================");

    return;
}


if (int.TryParse(maxDbWritesSetting, out var configuredMaxDbWrites))
{
    maxDbWrites = Math.Clamp(configuredMaxDbWrites, 1, 100);
}

var successfulDbWrites = 0;
var attemptedDbWrites = 0;



var simulateWriteLimit =
    Environment.GetEnvironmentVariable("SIMULATE_WRITE_LIMIT") == "YES";


if (simulateWriteLimit && enableDbWrite)
{
    Console.WriteLine(
        "ERROR: SIMULATE_WRITE_LIMIT and ENABLE_DB_WRITE cannot both be YES.");

    return;
}


if (simulateWriteLimit && !enableDbWrite)
{
    successfulDbWrites = maxDbWrites;
    Console.WriteLine("TEST MODE: Simulating DB write limit reached.");
}

Console.WriteLine($"Maximum DB writes: {maxDbWrites}");


Console.WriteLine(
    $"Batch save: {(enableBatchSave ? "ENABLED" : "DISABLED")}");


var maxBatches = 3;
if (int.TryParse(Environment.GetEnvironmentVariable("GEMINI_MAX_BATCHES"), out var configuredMaxBatches))
    maxBatches = Math.Clamp(configuredMaxBatches, 1, 20);

var batchDelaySeconds = 5;
if (int.TryParse(Environment.GetEnvironmentVariable("GEMINI_BATCH_DELAY_SECONDS"), out var configuredDelay))
    batchDelaySeconds = Math.Clamp(configuredDelay, 1, 60);

Console.WriteLine($"Maximum batches: {maxBatches}");
Console.WriteLine($"Gemini batch delay: {batchDelaySeconds}s");
Console.WriteLine($"Database write: {(enableDbWrite ? "ENABLED" : "DISABLED")}");

if (string.IsNullOrWhiteSpace(connectionString))
{
    Console.WriteLine("Missing DefaultConnection.");
    return;
}

if (string.IsNullOrWhiteSpace(apiKey))
{
    Console.WriteLine("Missing GEMINI_API_KEY.");
    return;
}

var options = new DbContextOptionsBuilder<JapaneseAIDbContext>()
    .UseNpgsql(connectionString)
    .Options;

if (Environment.GetEnvironmentVariable("TEST_REVIEW_PAYLOAD") == "YES")
{
    Console.WriteLine("========== REVIEW PAYLOAD TEST ==========");

    var passed = 0;
    var total = 0;

    void Test(
        string name,
        KanjiQualityReviewRecord review,
        bool shouldSucceed)
    {
        total++;

        try
        {
            var payload =
                KanjiQualityReviewPayloadBuilder.Build(review);

            var success =
                shouldSucceed &&
                !string.IsNullOrWhiteSpace(payload.ReviewJson) &&
                payload.SourceHash.Length == 64 &&
                payload.ReviewedAt.Kind == DateTimeKind.Utc;

            Console.WriteLine(
                $"{name}: {(success ? "PASS" : "FAIL")}");

            if (success)
                passed++;
        }
        catch (ArgumentException)
        {
            var success = !shouldSucceed;

            Console.WriteLine(
                $"{name}: {(success ? "PASS" : "FAIL")}");

            if (success)
                passed++;
        }
    }

    KanjiQualityReviewRecord CreateReview(
        string status,
        bool approved,
        bool withWarning = false,
        string? error = null)
    {
        return new KanjiQualityReviewRecord
        {
            KanjiId = 6,
            Kanji = "愛",
            EnglishMeanings = new List<string>
            {
                "love",
                "affection",
                "favourite"
            },
            VietnameseMeanings = new List<string>
            {
                "yêu",
                "tình yêu",
                "tình cảm",
                "ưa thích"
            },
            AIQualityStatus = status,
            IsAIApproved = approved,
            ReviewReason = "Kết quả kiểm tra thử nghiệm.",
            SuggestedMeanings = new List<string>(),
            QualityWarnings = withWarning
                ? new List<string> { "Cần kiểm tra lại nghĩa." }
                : new List<string>(),
            ReviewError = error
        };
    }

    Test(
        "TEST 1: Valid Approved",
        CreateReview("Approved", true),
        shouldSucceed: true);

    Test(
        "TEST 2: Approved with warning",
        CreateReview("Approved", true, withWarning: true),
        shouldSucceed: false);

    Test(
        "TEST 3: Approved but AI rejected",
        CreateReview("Approved", false),
        shouldSucceed: false);

    Test(
        "TEST 4: Valid NeedsReview",
        CreateReview("NeedsReview", false),
        shouldSucceed: true);

    Test(
        "TEST 5: Invalid ReviewError",
        CreateReview("ReviewError", false),
        shouldSucceed: false);

    Test(
        "TEST 6: Valid ReviewError",
        CreateReview(
            "ReviewError",
            false,
            error: "Gemini returned invalid JSON."),
        shouldSucceed: true);

    Test(
        "TEST 7: Unsupported status",
        CreateReview("PendingReview", false),
        shouldSucceed: false);


    Test(
        "TEST 8: Approved with review error",
        CreateReview(
            "Approved",
            true,
            error: "Gemini review failed."),
        shouldSucceed: false);

    Test(
        "TEST 9: NeedsReview without rejection or warnings",
        CreateReview("NeedsReview", true),
        shouldSucceed: false);

    Test(
        "TEST 10: ReviewError but AI approved",
        CreateReview(
            "ReviewError",
            true,
            error: "Invalid review response."),
        shouldSucceed: false);


    Console.WriteLine(
        $"Overall result: {(passed == total ? "PASS" : "FAIL")} " +
        $"({passed}/{total})");

    Console.WriteLine("========================================");
    return;
}


await using var db = new JapaneseAIDbContext(options);

if (Environment.GetEnvironmentVariable("TEST_REVIEW_WRITE_GUARD") == "YES")
{
    Console.WriteLine("========== REVIEW WRITE GUARD TEST ==========");

    // Prevent this test from enabling real AI Review writes.
    Environment.SetEnvironmentVariable(
        "ENABLE_AI_REVIEW_WRITE", null);

    var reviewSaver = new KanjiQualityReviewSaver(db);

    var testReview = new KanjiQualityReviewRecord
    {
        KanjiId = 6,
        Kanji = "愛",
        EnglishMeanings = new List<string>
        {
            "love",
            "affection",
            "favourite"
        },
        VietnameseMeanings = new List<string>
        {
            "yêu",
            "tình yêu",
            "tình cảm",
            "ưa thích"
        },
        AIQualityStatus = "Approved",
        IsAIApproved = true,
        ReviewReason = "Kiểm thử công tắc bảo vệ."
    };

    Console.WriteLine("TEST 1: DRY-RUN");

    var dryRunResult = await reviewSaver.SaveAsync(
        testReview,
        dryRun: true);

    Console.WriteLine("TEST 2: Write requested, guard disabled");

    var blockedResult = await reviewSaver.SaveAsync(
        testReview,
        dryRun: false);


    Console.WriteLine("TEST 3: Invalid review rejected in DRY-RUN");

    var invalidReview = new KanjiQualityReviewRecord
    {
        KanjiId = testReview.KanjiId,
        Kanji = testReview.Kanji,
        EnglishMeanings = testReview.EnglishMeanings.ToList(),
        VietnameseMeanings = testReview.VietnameseMeanings.ToList(),
        AIQualityStatus = "Approved",
        IsAIApproved = true,
        QualityWarnings = new List<string>
    {
        "Translation requires manual verification."
    }
    };



    Console.WriteLine("TEST 4: DRY-RUN does not consume write limit");

    attemptedAIReviewWrites = 0;
    successfulAIReviewWrites = 0;

    var firstDryRun = await SaveAIReviewWithLimitAsync(
        reviewSaver, testReview, dryRun: true);

    var secondDryRun = await SaveAIReviewWithLimitAsync(
        reviewSaver, testReview, dryRun: true);

    // Real-write requests are blocked by ENABLE_AI_REVIEW_WRITE,
    // but each request still consumes one attempt.
    var firstWriteBlocked = !await SaveAIReviewWithLimitAsync(
        reviewSaver, testReview, dryRun: false);

    var secondWriteBlocked = !await SaveAIReviewWithLimitAsync(
        reviewSaver, testReview, dryRun: false);

    var limitPassed =
        firstDryRun &&
        secondDryRun &&
        firstWriteBlocked &&
        secondWriteBlocked &&
        attemptedAIReviewWrites == 1 &&
        successfulAIReviewWrites == 0;

    Console.WriteLine(
        $"Attempted real writes: {attemptedAIReviewWrites}");

    Console.WriteLine(
        $"Successful real writes: {successfulAIReviewWrites}");

    Console.WriteLine(
        $"Write limit enforced: {(limitPassed ? "PASS" : "FAIL")}");



    var invalidReviewBlocked = false;

    try
    {
        await reviewSaver.SaveAsync(
            invalidReview,
            dryRun: true);
    }
    catch (ArgumentException)
    {
        invalidReviewBlocked = true;
    }

    Console.WriteLine(
        $"Invalid review blocked: " +
        $"{(invalidReviewBlocked ? "PASS" : "FAIL")}");



    var guardPassed =
    dryRunResult &&
    !blockedResult &&
    invalidReviewBlocked;



    var auditAfterGuardTest = await db
        .Set<JapaneseAI.DAL.Entities.AITranslationRecord>()
        .AsNoTracking()
        .Where(x =>
            x.EntityType == "Kanji" &&
            x.EntityId == 6 &&
            x.TargetLanguage == "vie")
        .Select(x => new
        {
            x.AIQualityStatus,
            x.AIReviewJson,
            x.AIReviewedAt,
            x.AIReviewSourceHash,
            x.ReviewStatus
        })
        .SingleOrDefaultAsync();

    var databaseUnchanged =
        auditAfterGuardTest is not null &&
        auditAfterGuardTest.AIQualityStatus == "NotReviewed" &&
        auditAfterGuardTest.AIReviewJson is null &&
        auditAfterGuardTest.AIReviewedAt is null &&
        auditAfterGuardTest.AIReviewSourceHash is null &&
        auditAfterGuardTest.ReviewStatus == "PendingReview";

    Console.WriteLine(
        $"Database unchanged: {(databaseUnchanged ? "PASS" : "FAIL")}");

    guardPassed = guardPassed && databaseUnchanged;


    Console.WriteLine(
        $"Overall result: {(guardPassed ? "PASS" : "FAIL")}");

    Console.WriteLine("=============================================");
    return;
}


var testReviewTransaction =
    Environment.GetEnvironmentVariable("TEST_REVIEW_TRANSACTION") == "YES";

if (testReviewTransaction)
{
    Console.WriteLine("========== REVIEW TRANSACTION TEST ==========");

    var qualitySaver = new KanjiQualityReviewSaver(db);


    var auditStatus = await db.Set<JapaneseAI.DAL.Entities.AITranslationRecord>()
        .AsNoTracking()
        .Where(x =>
            x.EntityType == "Kanji" &&
            x.EntityId == 6 &&
            x.TargetLanguage == "vie")
        .Select(x => new
        {
            x.Status,
            x.ReviewStatus,
            x.AIQualityStatus,
            x.AIReviewedAt
        })
        .SingleOrDefaultAsync();

    Console.WriteLine("========== AI QUALITY STATUS TEST ==========");

    if (auditStatus is null)
    {
        Console.WriteLine("Audit not found.");
        return;
    }

    Console.WriteLine($"Translation status: {auditStatus.Status}");
    Console.WriteLine($"Human review status: {auditStatus.ReviewStatus}");
    Console.WriteLine($"AI quality status: {auditStatus.AIQualityStatus}");
    Console.WriteLine($"AI reviewed at: {auditStatus.AIReviewedAt?.ToString("O") ?? "NULL"}");

    var statusPassed =
        auditStatus.Status == "Completed" &&
        auditStatus.ReviewStatus == "PendingReview" &&
        auditStatus.AIQualityStatus == "NotReviewed" &&
        auditStatus.AIReviewedAt is null;

    Console.WriteLine(
        $"Status test: {(statusPassed ? "PASS" : "FAIL")}");

    Console.WriteLine("============================================");


    var sourceKanji = await db.Kanjis
        .AsNoTracking()
        .Where(k => k.Id == 6)
        .Select(k => new
        {
            k.Literal,
            EnglishMeanings = k.Meanings
                .Where(m => m.Language == "eng")
                .OrderBy(m => m.Id)
                .Select(m => m.Meaning)
                .ToList()
        })
        .SingleOrDefaultAsync();

    Console.WriteLine("========== DATABASE SOURCE ==========");

    if (sourceKanji is null)
    {
        Console.WriteLine("Kanji ID 6 not found.");
        return;
    }

    Console.WriteLine($"Kanji: {sourceKanji.Literal}");
    Console.WriteLine($"English count: {sourceKanji.EnglishMeanings.Count}");

    foreach (var meaning in sourceKanji.EnglishMeanings)
    {
        Console.WriteLine($"English: {meaning}");
    }

    Console.WriteLine("=====================================");


    var matchedReview = new KanjiQualityReviewRecord
    {
        KanjiId = 6,
        Kanji = "愛",
        EnglishMeanings = new List<string>
{
    "love",
    "affection",
    "favourite"
},
        VietnameseMeanings = new List<string>
        {
            "yêu",
            "tình yêu",
            "tình cảm",
            "ưa thích"
        },
        AIQualityStatus = "Approved",
        IsAIApproved = true,
        ReviewReason = "Bản dịch phù hợp với nghĩa gốc."
    };

    Console.WriteLine("TEST 1: Matching translation");
    var matched = await qualitySaver.TestReviewTransactionAsync(
        matchedReview);

    var mismatchedReview = new KanjiQualityReviewRecord
    {
        KanjiId = 6,
        Kanji = "愛",
        EnglishMeanings = new List<string> { "love" },
        VietnameseMeanings = new List<string>
        {
            "yêu",
            "tình yêu",
            "khác nội dung",
            "ưa thích"
        }
    };

    Console.WriteLine();
    Console.WriteLine("TEST 2: Mismatched translation");
    var mismatched = await qualitySaver.TestReviewTransactionAsync(
        mismatchedReview);


    Console.WriteLine();
    Console.WriteLine("TEST 3: Changed English meanings");

    var changedEnglishReview = new KanjiQualityReviewRecord
    {
        KanjiId = 6,
        Kanji = "愛",
        EnglishMeanings = new List<string>
    {
        "completely different English meaning"
    },
        VietnameseMeanings = new List<string>
    {
        "yêu",
        "tình yêu",
        "tình cảm",
        "ưa thích"
    }
    };

    var changedEnglish =
        await qualitySaver.TestReviewTransactionAsync(
            changedEnglishReview);


    Console.WriteLine();
    Console.WriteLine("TEST 4: Already AI-reviewed audit");


    Console.WriteLine();
    Console.WriteLine("TEST 5: Already human-approved audit");

    var humanApprovedAudit = await db
        .Set<JapaneseAI.DAL.Entities.AITranslationRecord>()
        .SingleAsync(x =>
            x.EntityType == "Kanji" &&
            x.EntityId == 6 &&
            x.TargetLanguage == "vie");

    // Simulate human approval in memory only.
    humanApprovedAudit.ReviewStatus = "Approved";

    var humanApprovedResult =
        await qualitySaver.TestReviewTransactionAsync(matchedReview);

    // Remove any unsaved in-memory changes.
    db.ChangeTracker.Clear();

    Console.WriteLine(
        $"Human-approved audit blocked: " +
        $"{(!humanApprovedResult ? "PASS" : "FAIL")}");


    var trackedAudit = await db
        .Set<JapaneseAI.DAL.Entities.AITranslationRecord>()
        .SingleAsync(x =>
            x.EntityType == "Kanji" &&
            x.EntityId == 6 &&
            x.TargetLanguage == "vie");

    trackedAudit.AIQualityStatus = "Approved";

    var alreadyReviewed =
        await qualitySaver.TestReviewTransactionAsync(matchedReview);

    // Restore the in-memory state without saving.
    db.ChangeTracker.Clear();

    Console.WriteLine(
        $"Already reviewed blocked: {(!alreadyReviewed ? "PASS" : "FAIL")}");


    Console.WriteLine();
    Console.WriteLine(
        $"Overall result: " +
        $"{(matched && !mismatched && !changedEnglish && !alreadyReviewed && !humanApprovedResult ? "PASS" : "FAIL")}");


    var auditAfterTest = await db
        .Set<JapaneseAI.DAL.Entities.AITranslationRecord>()
        .AsNoTracking()
        .Where(x =>
            x.EntityType == "Kanji" &&
            x.EntityId == 6 &&
            x.TargetLanguage == "vie")
        .Select(x => new
        {
            x.AIQualityStatus,
            x.AIReviewJson,
            x.AIReviewedAt,
            x.AIReviewSourceHash,
            x.ReviewStatus
        })
        .SingleOrDefaultAsync();

    var rollbackPassed =
        auditAfterTest is not null &&
        auditAfterTest.AIQualityStatus == "NotReviewed" &&
        auditAfterTest.AIReviewJson is null &&
        auditAfterTest.AIReviewedAt is null &&
        auditAfterTest.AIReviewSourceHash is null &&
        auditAfterTest.ReviewStatus == "PendingReview";

    Console.WriteLine();
    Console.WriteLine("========== ROLLBACK VERIFICATION ==========");
    Console.WriteLine(
        $"AI quality status: {auditAfterTest?.AIQualityStatus ?? "NOT FOUND"}");
    Console.WriteLine(
        $"AI review JSON: {(auditAfterTest?.AIReviewJson is null ? "NULL" : "NOT NULL")}");
    Console.WriteLine(
        $"AI reviewed at: {(auditAfterTest?.AIReviewedAt is null ? "NULL" : "NOT NULL")}");
    Console.WriteLine(
        $"AI source hash: {(auditAfterTest?.AIReviewSourceHash is null ? "NULL" : "NOT NULL")}");
    Console.WriteLine(
        $"Human review status: {auditAfterTest?.ReviewStatus ?? "NOT FOUND"}");
    Console.WriteLine(
        $"Rollback verification: {(rollbackPassed ? "PASS" : "FAIL")}");
    Console.WriteLine("===========================================");



    Console.WriteLine("=============================================");
    return;
}


var testReviewAudit =
    Environment.GetEnvironmentVariable("TEST_REVIEW_AUDIT") == "YES";

if (testReviewAudit)
{
    Console.WriteLine("========== REVIEW AUDIT TEST ==========");

    var qualitySaver = new KanjiQualityReviewSaver(db);

    var matchedReview = new KanjiQualityReviewRecord
    {
        KanjiId = 6,
        Kanji = "愛",
        EnglishMeanings = new List<string> { "love" },
        VietnameseMeanings = new List<string>
        {
            "yêu",
            "tình yêu",
            "tình cảm",
            "ưa thích"
        }
    };

    Console.WriteLine("TEST 1: Matching translation");
    var matched = await qualitySaver.CheckAuditAsync(matchedReview);

    var mismatchedReview = new KanjiQualityReviewRecord
    {
        KanjiId = 6,
        Kanji = "愛",
        EnglishMeanings = new List<string> { "love" },
        VietnameseMeanings = new List<string>
        {
            "yêu",
            "tình yêu",
            "khác nội dung",
            "ưa thích"
        }
    };

    Console.WriteLine("TEST 2: Mismatched translation");
    var mismatched = await qualitySaver.CheckAuditAsync(mismatchedReview);

    var missingReview = new KanjiQualityReviewRecord
    {
        KanjiId = 999999,
        Kanji = "不存在",
        EnglishMeanings = new List<string> { "nonexistent" },
        VietnameseMeanings = new List<string> { "không tồn tại" }
    };

    Console.WriteLine("TEST 3: Missing audit");
    var missing = await qualitySaver.CheckAuditAsync(missingReview);

    Console.WriteLine();
    Console.WriteLine(
        $"Overall result: {(matched && !mismatched && !missing ? "PASS" : "FAIL")}");

    Console.WriteLine("=======================================");
    return;
}

using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(120) };

var processedKanjiIds = new HashSet<int>();
var completedBatches = 0;
var failedBatches = 0;
var translatedKanjiCount = 0;
var saverSuccessCount = 0;
var saverSkippedCount = 0;
var qualitySkippedCount = 0;
var totalReviewErrors = 0;


for (var batchNumber = 1; batchNumber <= maxBatches; batchNumber++)
{
    // Không gọi Gemini nếu đã đạt giới hạn ghi.


    if ((enableDbWrite && attemptedDbWrites >= maxDbWrites) || (simulateWriteLimit && successfulDbWrites >= maxDbWrites))
    {
        Console.WriteLine(
            $"DB write limit reached ({successfulDbWrites}/{maxDbWrites}).");

        Console.WriteLine(
            "Stopping worker before the next Gemini request.");

        break;
    }
    Console.WriteLine();
    Console.WriteLine($"========== BATCH {batchNumber}/{maxBatches} ==========");

    try
    {
        Console.WriteLine("Reading Kanji from PostgreSQL...");

        var kanjis = await db.Kanjis
            .AsNoTracking()
            .Where(k =>
                k.Meanings.Any(m => m.Language == "eng") &&
                !k.Meanings.Any(m => m.Language == "vie") &&
                !processedKanjiIds.Contains(k.Id))
            .OrderBy(k => k.Id)
            .Take(10)
            .Select(k => new
            {
                k.Id,
                k.Literal,
                EnglishMeanings = k.Meanings
                    .Where(m => m.Language == "eng")
                    .OrderBy(m => m.Id)
                    .Select(m => m.Meaning)
                    .ToList(),
                SinoVietnameseReadings = k.Readings
                    .Where(r => r.Type == "SinoVietnamese")
                    .Select(r => r.Reading)
                    .ToList()
            })
            .ToListAsync();

        if (kanjis.Count == 0)
        {
            Console.WriteLine("No untranslated Kanji found. Nothing to process.");
            break;
        }

        Console.WriteLine($"Found {kanjis.Count} Kanji.");
        foreach (var kanji in kanjis)
            processedKanjiIds.Add(kanji.Id);

        Console.WriteLine($"Model: {model}");
        Console.WriteLine($"Mode: {(enableDbWrite ? "WRITE (first Kanji only)" : "DRY-RUN")}");

        var inputJson = JsonSerializer.Serialize(kanjis);
        var prompt = """
        You are an expert Japanese-to-Vietnamese dictionary translator.

        Translate the English meanings of the following Japanese Kanji
        into natural, accurate Vietnamese dictionary meanings.

        Rules:
        1. Preserve the original numeric ID exactly.
        2. Use the Kanji and Sino-Vietnamese readings as context.
        3. Translate semantic meanings, not merely Sino-Vietnamese readings.
        4. Preserve distinct meanings when they are genuinely different.
        5. Keep meanings concise and suitable for a dictionary.
        6. Do not invent meanings absent from the English source.
        7. Return exactly one object for every input Kanji.
        8. Do NOT return the Kanji character in the output.
        9. Return only valid JSON in this format:

        {
          "translations": [
            {
              "id": 1,
              "vietnameseMeanings": ["nghĩa 1", "nghĩa 2"]
            }
          ]
        }

        Input data:
        """ + "\n" + inputJson;

        var requestBody = new
        {
            contents = new[]
            {
                new { parts = new[] { new { text = prompt } } }
            },
            generationConfig = new
            {
                responseMimeType = "application/json",
                temperature = 0.2,
                maxOutputTokens = 4096
            }
        };

        var url = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(model)}:generateContent";
        var requestJson = JsonSerializer.Serialize(requestBody);
        Console.WriteLine("Sending batch to Gemini...");

        using var response = await GeminiRetryHelper.SendAsync(
            http,
            createRequest: () =>
            {
                var request = new HttpRequestMessage(HttpMethod.Post, url);
                request.Headers.Add("x-goog-api-key", apiKey);
                request.Content = new StringContent(
                    requestJson,
                    System.Text.Encoding.UTF8,
                    "application/json");
                return request;
            },
            maxAttempts: 4);

        if (!response.IsSuccessStatusCode)
        {
            Console.WriteLine($"Gemini HTTP error: {(int)response.StatusCode} {response.ReasonPhrase}");
            failedBatches++;
            break;
        }

        using var responseJson = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());
        var root = responseJson.RootElement;

        if (!root.TryGetProperty("candidates", out var candidates) ||
            candidates.ValueKind != JsonValueKind.Array ||
            candidates.GetArrayLength() == 0)
        {
            Console.WriteLine("Gemini returned no candidates.");
            failedBatches++;
            break;
        }

        var parts = candidates[0].GetProperty("content").GetProperty("parts");
        var text = string.Concat(
            parts.EnumerateArray()
                .Where(p => p.TryGetProperty("text", out _))
                .Select(p => p.GetProperty("text").GetString()));

        if (string.IsNullOrWhiteSpace(text))
        {
            Console.WriteLine("Gemini returned empty text.");
            failedBatches++;
            break;
        }

        TranslationBatch? result;
        try
        {
            result = JsonSerializer.Deserialize<TranslationBatch>(
                text,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }
        catch (JsonException)
        {
            Console.WriteLine("Gemini returned invalid translation JSON.");
            failedBatches++;
            break;
        }

        if (result?.Translations is null || result.Translations.Count != kanjis.Count)
        {
            Console.WriteLine("Translation count mismatch.");
            failedBatches++;
            break;
        }

        var expected = kanjis.ToDictionary(k => k.Id, k => k.Literal);
        var valid = result.Translations.All(t =>
            expected.ContainsKey(t.Id) &&
            t.VietnameseMeanings is { Count: > 0 } &&
            t.VietnameseMeanings.All(m =>
                !string.IsNullOrWhiteSpace(m) && m.Length <= 500));

        var uniqueIds = result.Translations.Select(t => t.Id).Distinct().Count() == kanjis.Count;

        if (!valid || !uniqueIds)
        {
            Console.WriteLine("Translation validation failed.");
            Console.WriteLine("\n=== VALIDATION DETAILS ===");
            Console.WriteLine($"Expected count: {kanjis.Count}");
            Console.WriteLine($"Actual count: {result.Translations.Count}");
            Console.WriteLine($"Unique IDs: {uniqueIds}");

            foreach (var item in result.Translations)
            {
                var idExists = expected.TryGetValue(item.Id, out var expectedKanji);
                var meaningsValid = item.VietnameseMeanings is { Count: > 0 } &&
                    item.VietnameseMeanings.All(m =>
                        !string.IsNullOrWhiteSpace(m) && m.Length <= 500);

                Console.WriteLine("------------------------------");
                Console.WriteLine($"ID: {item.Id}");
                Console.WriteLine($"ID exists: {idExists}");
                Console.WriteLine($"Original Kanji: {(idExists ? expectedKanji : "UNKNOWN")}");
                Console.WriteLine($"Meanings valid: {meaningsValid}");
                Console.WriteLine($"Vietnamese: {string.Join("; ", item.VietnameseMeanings ?? [])}");
            }

            Console.WriteLine("==============================");
            failedBatches++;
            break;
        }

        completedBatches++;
        translatedKanjiCount += result.Translations.Count;

        foreach (var item in result.Translations.OrderBy(t => t.Id))
        {
            var source = kanjis.Single(k => k.Id == item.Id);
            Console.WriteLine("------------------------------");
            Console.WriteLine($"ID: {item.Id}");
            Console.WriteLine($"Kanji: {source.Literal}");
            Console.WriteLine($"English: {string.Join("; ", source.EnglishMeanings)}");
            Console.WriteLine($"Sino-Vietnamese: {string.Join(", ", source.SinoVietnameseReadings)}");
            Console.WriteLine($"Vietnamese: {string.Join("; ", item.VietnameseMeanings)}");
        }

        Console.WriteLine("------------------------------");
        var firstKanjiId = kanjis[0].Id;
        var testTranslation = result.Translations.FirstOrDefault(t => t.Id == firstKanjiId);

        if (testTranslation is null)
        {
            Console.WriteLine($"TEST SAVER SKIPPED: Kanji ID {firstKanjiId} not found in batch.");
            saverSkippedCount++;
        }
        else
        {

            var saver = new KanjiTranslationSaver(db);

            // Mặc định chỉ xử lý 1 Kanji.
            // Khi bật ENABLE_BATCH_SAVE=YES, xử lý toàn bộ batch.
            var translationsToSave = enableBatchSave
                ? result.Translations.OrderBy(t => t.Id).ToList()
                : result.Translations
                    .Where(t => t.Id == kanjis.First().Id)
                    .ToList();

            Console.WriteLine(
                $"Saver mode: {(enableBatchSave ? "FULL BATCH" : "SINGLE KANJI")}");

            Console.WriteLine(
                $"Saver items: {translationsToSave.Count}");

            var reviewPassedKanjiIds = new HashSet<int>();
            if (enableBatchReview)
            {
                Console.WriteLine();
                Console.WriteLine("========== BATCH QUALITY REVIEW ==========");


                using var reviewHttpClient = new HttpClient
                {
                    Timeout = TimeSpan.FromSeconds(120)
                };

                var batchReviewer = new KanjiTranslationReviewer(
                    reviewHttpClient,
                    apiKey,
                    model
                );


                var qualityValidator = new KanjiTranslationQualityValidator();

                var aiApprovedCount = 0;
                var needsReviewCount = 0;
                var reviewFailedCount = 0;

                foreach (var translation in result.Translations)
                {
                    var sourceKanji = kanjis.First(k => k.Id == translation.Id);

                    try
                    {
                        var review = await batchReviewer.ReviewAsync(
                            kanjiId: translation.Id,
                            kanji: sourceKanji.Literal,
                            englishMeanings: string.Join("; ", sourceKanji.EnglishMeanings),
                            vietnameseMeanings: translation.VietnameseMeanings
                        );

                        var warnings = qualityValidator.Validate(
                            englishMeanings: string.Join("; ", sourceKanji.EnglishMeanings),
                            vietnameseMeanings: translation.VietnameseMeanings,
                            review: review
                        );

                        if (review.IsApproved)
                        {
                            aiApprovedCount++;
                        }

                        if (review.IsApproved && warnings.Count == 0)
                        {
                            reviewPassedKanjiIds.Add(translation.Id);
                        }
                        else
                        {
                            needsReviewCount++;
                        }

                        Console.WriteLine(
                            $"Kanji {translation.Id} ({sourceKanji.Literal}): " +
                            $"AI={(review.IsApproved ? "APPROVED" : "REJECTED")}, " +
                            $"Warnings={warnings.Count}");

                        foreach (var warning in warnings)
                        {
                            Console.WriteLine($"  WARNING: {warning}");
                        }
                    }
                    catch (Exception ex)
                    {
                        reviewFailedCount++;

                        Console.WriteLine(
                            $"Kanji {translation.Id}: REVIEW ERROR - {ex.Message}");
                    }
                }

                Console.WriteLine();
                Console.WriteLine($"AI approved: {aiApprovedCount}");
                Console.WriteLine($"Needs review: {needsReviewCount}");
                Console.WriteLine($"Review errors: {reviewFailedCount}");
                totalReviewErrors += reviewFailedCount;
                Console.WriteLine("==========================================");
            }





            foreach (var translation in translationsToSave)
            {
                if (enableBatchReview && !reviewPassedKanjiIds.Contains(translation.Id))
                {
                    Console.WriteLine(
                        $"QUALITY SKIPPED: Kanji {translation.Id} did not pass review.");

                    qualitySkippedCount++;
                    continue;
                }
                // Chỉ giới hạn số lượt thử khi ghi thật.
                if (enableDbWrite && attemptedDbWrites >= maxDbWrites)
                {
                    Console.WriteLine(
                        $"DB write attempt limit reached: {attemptedDbWrites}/{maxDbWrites}.");
                    break;
                }

                if (enableDbWrite)
                {
                    attemptedDbWrites++;
                }

                var saveResult = await saver.SaveAsync(
                    new KanjiTranslationResult
                    {
                        KanjiId = translation.Id,
                        VietnameseMeanings = translation.VietnameseMeanings,
                        Provider = "Google",
                        Model = model
                    },
                    dryRun: !enableDbWrite || enableBatchReview
                );

                if (saveResult)
                {
                    saverSuccessCount++;

                    if (enableDbWrite)
                    {
                        successfulDbWrites++;
                    }
                }
                else
                {
                    saverSkippedCount++;
                }
            }


        }

        if (enableDbWrite)
        {
            Console.WriteLine("WRITE MODE COMPLETED.");
            Console.WriteLine("Check SAVED/SKIPPED messages for database results.");
        }
        else
        {
            Console.WriteLine("DRY-RUN COMPLETED.");
            Console.WriteLine("No database changes were made.");
        }
    }
    catch (Exception ex)
    {
        failedBatches++;
        Console.WriteLine($"BATCH FAILED: {ex.GetType().Name}: {ex.Message}");
        Console.WriteLine("Stopping Worker to avoid skipping a failed batch.");
        break;
    }

    if (batchNumber < maxBatches)
    {
        Console.WriteLine($"Waiting {batchDelaySeconds}s before next batch...");
        await Task.Delay(TimeSpan.FromSeconds(batchDelaySeconds));
    }
}

Console.WriteLine();
Console.WriteLine("========== WORKER SUMMARY ==========");
Console.WriteLine($"Completed batches: {completedBatches}");
Console.WriteLine($"Failed batches: {failedBatches}");
Console.WriteLine($"Translated Kanji: {translatedKanjiCount}");
Console.WriteLine($"Saver accepted: {saverSuccessCount}");
Console.WriteLine($"Saver skipped: {saverSkippedCount}");
Console.WriteLine($"Quality skipped: {qualitySkippedCount}");
Console.WriteLine($"Total review errors: {totalReviewErrors}");
Console.WriteLine($"Database write: {(enableDbWrite ? "ENABLED" : "DISABLED")}");
Console.WriteLine($"Successful DB writes: {successfulDbWrites}");
Console.WriteLine($"Maximum DB writes: {maxDbWrites}");
Console.WriteLine($"Attempted DB writes: {attemptedDbWrites}");
Console.WriteLine("====================================");

public sealed class TranslationBatch
{
    public List<KanjiTranslation> Translations { get; set; } = [];
}

public sealed class KanjiTranslation
{
    public int Id { get; set; }
    public List<string> VietnameseMeanings { get; set; } = [];
}
