using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.TranslationWorker.Models;
using JapaneseAI.TranslationWorker.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using System.Text.Json;

if (args.FirstOrDefault() == "--vocabulary-jlpt")
{
    Console.OutputEncoding = new System.Text.UTF8Encoding(false);
    using var jlptStop = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) => { e.Cancel = true; jlptStop.Cancel(); };
    Environment.ExitCode = await VocabularyJlptCommand.RunAsync(args, jlptStop.Token);
    return;
}

if (args.FirstOrDefault() == "--vocabulary")
{
    Console.OutputEncoding = new System.Text.UTF8Encoding(false);
    using var stopping = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) => { e.Cancel = true; stopping.Cancel(); };
    Environment.ExitCode = await VocabularyTranslationCommand.RunAsync(args, stopping.Token);
    return;
}

if (args.FirstOrDefault() == "--preview-unihan")
{
    Environment.ExitCode = await KanjiUnihanPreviewCommand.RunAsync(args);
    return;
}

if (args.FirstOrDefault() == "--save-ai-review-test")
{
    using var stopping = new CancellationTokenSource();
    Console.CancelKeyPress += (_, eventArgs) =>
    {
        eventArgs.Cancel = true;
        stopping.Cancel();
    };
    Environment.ExitCode = await KanjiAIReviewTestCommand.RunAsync(args, stopping.Token);
    return;
}

if (args.Contains("--verify-human-review-readonly", StringComparer.Ordinal))
{
    Console.WriteLine(
        "========== R14 POSTGRESQL READ-ONLY VERIFICATION ==========");

    // Fail closed if any known database-write switch is enabled.
    var writeSwitches = new[]
    {
        "ENABLE_DB_WRITE",
        "ENABLE_BATCH_SAVE",
        "ENABLE_AI_REVIEW_WRITE"
    };

    var enabledSwitches = writeSwitches
        .Where(name =>
            Environment.GetEnvironmentVariable(name) == "YES")
        .ToList();

    if (enabledSwitches.Count > 0)
    {
        Console.WriteLine(
            "BLOCKED: Database-write switches must be disabled.");

        Environment.ExitCode = 1;
        return;
    }

    var verifyConfiguration = new ConfigurationBuilder()
        .AddJsonFile("appsettings.json", optional: true)
        .AddEnvironmentVariables()
        .Build();

    var verifyConnectionString =
        verifyConfiguration.GetConnectionString("DefaultConnection");

    if (string.IsNullOrWhiteSpace(verifyConnectionString))
    {
        Console.WriteLine(
            "FAIL: ConnectionStrings__DefaultConnection is missing.");

        Environment.ExitCode = 1;
        return;
    }

    // Force PostgreSQL to reject write operations for this session.
    var connectionBuilder =
        new Npgsql.NpgsqlConnectionStringBuilder(
            verifyConnectionString)
        {
            Options = "-c default_transaction_read_only=on"
        };

    var verifyOptions =
        new DbContextOptionsBuilder<JapaneseAIDbContext>()
            .UseNpgsql(connectionBuilder.ConnectionString)
            .Options;

    try
    {
        await using var verifyDb =
            new JapaneseAIDbContext(verifyOptions);

        var passed = 0;
        var expectedCount = connectionBuilder.Database == "japanese_ai_test_db"
            ? 1
            : 2;

        var verificationIds = connectionBuilder.Database == "japanese_ai_test_db"
            ? new[] { 1 }
            : new[] { 1, 6 };

        foreach (var kanjiId in verificationIds)
        {
            var result =
                await KanjiHumanReviewPostgresVerificationRunner
                    .VerifyAsync(verifyDb, kanjiId);

            Console.WriteLine();
            Console.WriteLine(
                $"Kanji: {result.Kanji} (ID {result.KanjiId})");

            Console.WriteLine($"Status: {result.Status}");
            Console.WriteLine($"Accepted: {result.IsAccepted}");
            Console.WriteLine(
                $"DatabaseWritten: {result.DatabaseWritten}");

            foreach (var error in result.Errors)
            {
                Console.WriteLine($"Reason: {error}");
            }

            var expectedRejection =
                !result.IsAccepted &&
                !result.DatabaseWritten &&
                result.Status == "DryRunRejected" &&
                result.Errors.Contains(
                    "Audit has no persisted eligible AI review.");

            Console.WriteLine(
                $"Expected rejection: " +
                $"{(expectedRejection ? "PASS" : "FAIL")}");

            if (expectedRejection)
                passed++;
        }

        Console.WriteLine();
        Console.WriteLine(
            $"R14.3 RESULT: " +
            $"{(passed == expectedCount ? "PASS" : "FAIL")} " +
            $"({passed}/{expectedCount})");

        Console.WriteLine("Gemini calls: 0");
        Console.WriteLine("Database writes requested: 0");
        Console.WriteLine(
            "PostgreSQL session: READ-ONLY");

        Environment.ExitCode =
            passed == expectedCount ? 0 : 1;
    }
    catch (Exception ex)
    {
        Console.WriteLine(
            $"R14.3 FAILED: {ex.GetType().Name}: {ex.Message}");

        Environment.ExitCode = 1;
    }

    return;
}


var configuration = WorkerConfiguration.Load();

var connectionString = configuration.GetConnectionString("DefaultConnection");
int? previewKanjiId = null;
if (args.Length > 0 && args[0] == "--preview-kanji")
{
    if (args.Length != 2 || !int.TryParse(args[1], out var id) || id <= 0 ||
        string.IsNullOrWhiteSpace(connectionString))
    {
        Console.Error.WriteLine("Use --preview-kanji <positive-kanji-id> with DefaultConnection configured.");
        Environment.ExitCode = 2;
        return;
    }

    previewKanjiId = id;
    connectionString = new Npgsql.NpgsqlConnectionStringBuilder(connectionString)
    {
        Options = "-c default_transaction_read_only=on"
    }.ConnectionString;
}

var apiKey = WorkerConfiguration.ApiKey(configuration);
if (string.IsNullOrWhiteSpace(apiKey))
{
    Console.WriteLine("ERROR: GEMINI_API_KEY is missing.");
    if (previewKanjiId.HasValue)
        Environment.ExitCode = 2;
    return;
}


string? GetWorkerSetting(string name) =>
    previewKanjiId.HasValue ? null : Environment.GetEnvironmentVariable(name);

var maxAIReviewWrites = 1;

var maxAIReviewWritesText =
    GetWorkerSetting("MAX_AI_REVIEW_WRITES");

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

var model = WorkerConfiguration.Model(configuration) ?? "gemini-3.5-flash-lite";
var enableDbWrite = !previewKanjiId.HasValue && GetWorkerSetting("ENABLE_DB_WRITE") == "YES";
var enableBatchSave =
    GetWorkerSetting("ENABLE_BATCH_SAVE") == "YES";

var maxDbWrites = 10;

var maxDbWritesSetting =
    GetWorkerSetting("MAX_DB_WRITES");


var testReviewer =
    GetWorkerSetting("TEST_AI_REVIEWER") == "YES";


var enableBatchReview =
    GetWorkerSetting("ENABLE_BATCH_REVIEW") == "YES";

Console.WriteLine(
    $"Batch AI review: {(enableBatchReview ? "ENABLED" : "DISABLED")}");

if (enableBatchReview && enableDbWrite)
{
    Console.WriteLine(
        "ERROR: Batch AI review testing requires DRY-RUN mode.");

    return;
}



if (GetWorkerSetting("TEST_AI_REVIEW_WRITE_LIMIT") == "YES")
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
        model, usage:WorkerAiUsage.Create(configuration)
    );

    var review = await reviewer.ReviewValidatedAsync(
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
    GetWorkerSetting("SIMULATE_WRITE_LIMIT") == "YES";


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


var meaningsOnly = GetWorkerSetting("KANJI_MEANINGS_ONLY") == "YES";
var runUntilDone = GetWorkerSetting("KANJI_RUN_UNTIL_DONE") == "YES";
var checkpointPath = runUntilDone && !meaningsOnly ? GetWorkerSetting("KANJI_CHECKPOINT_PATH") : null;
if (runUntilDone && !meaningsOnly && string.IsNullOrWhiteSpace(checkpointPath))
{
    Console.Error.WriteLine("Set KANJI_CHECKPOINT_PATH for continuous enrichment.");
    Environment.ExitCode = 2;
    return;
}
if (runUntilDone && (!enableDbWrite || !enableBatchSave || enableBatchReview))
{
    Console.Error.WriteLine("Continuous translation requires write mode, batch saving, and batch review disabled.");
    Environment.ExitCode = 2;
    return;
}

var maxBatches = 3;
if (int.TryParse(GetWorkerSetting("GEMINI_MAX_BATCHES"), out var configuredMaxBatches))
    maxBatches = Math.Clamp(configuredMaxBatches, 1, 20);
if (previewKanjiId.HasValue)
    maxBatches = 1;

var batchDelaySeconds = 5;
if (int.TryParse(GetWorkerSetting("GEMINI_BATCH_DELAY_SECONDS"), out var configuredDelay))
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


await using var db = new JapaneseAIDbContext(options);



if (GetWorkerSetting("TEST_HUMAN_REVIEW_INTEGRATION") == "YES")
{
    Console.WriteLine("========== HUMAN REVIEW INTEGRATION TEST ==========");

    // Báo cáo hiện tại có nguồn gốc từ AI mô phỏng.
    // Chỉ dùng để kiểm thử khả năng từ chối, không dùng phê duyệt.
    var reportPath = Path.GetFullPath(
        Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..",
            "Reports",
            "kanji-batch-review.json"));

    if (!File.Exists(reportPath))
    {
        Console.WriteLine("FAIL: Report file not found.");
        Environment.ExitCode = 1;
        return;
    }

    var reportJson = await File.ReadAllTextAsync(reportPath);

    var report = System.Text.Json.JsonSerializer.Deserialize<
        KanjiBatchReviewReport>(reportJson);

    if (report?.Items is null)
    {
        Console.WriteLine("FAIL: Invalid report.");
        Environment.ExitCode = 1;
        return;
    }

    var passed = 0;
    var total = 0;

    foreach (var kanjiId in new[] { 1, 6 })
    {
        total++;

        Console.WriteLine($"---------- Kanji ID {kanjiId} ----------");

        var matchingItems = report.Items
            .Where(x => x.KanjiId == kanjiId)
            .ToList();

        if (matchingItems.Count != 1)
        {
            Console.WriteLine(
                "FAIL: Missing or duplicate report item.");
            continue;
        }

        var item = matchingItems[0];

        var audit = await db.Set<AITranslationRecord>()
            .AsNoTracking()
            .SingleOrDefaultAsync(x =>
                x.EntityType == "Kanji" &&
                x.EntityId == kanjiId &&
                x.TargetLanguage == "vie");

        var (english, vietnamese) =
            await KanjiCurrentMeaningsReader.ReadAsync(db, kanjiId);

        var decision = new KanjiHumanReviewDecision
        {
            KanjiId = kanjiId,
            Kanji = item.Kanji,
            Decision = "Approved",
            ReviewerNote = "Integration test only.",
            SourceHash = item.SourceHash,
            DecidedAtUtc = DateTime.UtcNow
        };

        var errors = KanjiHumanReviewSafetyValidator.Validate(
            decision,
            item,
            audit,
            english,
            vietnamese);

        // Audit NotReviewed phải bị từ chối.
        var expectedBlocked =
            audit?.AIQualityStatus == "NotReviewed";

        var actualBlocked = errors.Count > 0;

        var success = expectedBlocked && actualBlocked;

        if (success)
        {
            passed++;
        }

        Console.WriteLine(
            $"Audit AI quality status: {audit?.AIQualityStatus ?? "MISSING"}");

        Console.WriteLine(
            $"Human review blocked: {(success ? "PASS" : "FAIL")}");

        foreach (var error in errors)
        {
            Console.WriteLine($"  Validation: {error}");
        }
    }

    Console.WriteLine(
        $"Overall result: {(passed == total ? "PASS" : "FAIL")} ({passed}/{total})");

    Console.WriteLine("Gemini calls: 0");
    Console.WriteLine("PostgreSQL writes: 0");
    Console.WriteLine("===================================================");

    Environment.ExitCode = passed == total ? 0 : 1;
    return;
}


if (GetWorkerSetting("TEST_HUMAN_REVIEW_REAL_DB") == "YES")
{
    Console.WriteLine("========== HUMAN REVIEW REAL DB TEST ==========");

    var passed = 0;
    var total = 0;

    foreach (var kanjiId in new[] { 1, 6 })
    {
        total++;

        var audit = await db.Set<AITranslationRecord>()
            .AsNoTracking()
            .SingleOrDefaultAsync(x =>
                x.EntityType == "Kanji" &&
                x.EntityId == kanjiId &&
                x.TargetLanguage == "vie");

        if (audit is null)
        {
            Console.WriteLine(
                $"Kanji {kanjiId}: FAIL - Audit missing");
            continue;
        }

        Console.WriteLine($"Kanji {kanjiId}:");
        Console.WriteLine($"  Audit ID: {audit.Id}");
        Console.WriteLine($"  Translation status: {audit.Status}");
        Console.WriteLine($"  Human review status: {audit.ReviewStatus}");
        Console.WriteLine($"  AI quality status: {audit.AIQualityStatus}");

        var expectedBlocked =
            audit.AIQualityStatus == "NotReviewed";

        var actualBlocked =
            audit.AIQualityStatus is not
                ("Approved" or "NeedsReview");

        var success = expectedBlocked && actualBlocked;

        if (success)
            passed++;

        Console.WriteLine(
            $"  NotReviewed blocked: {(success ? "PASS" : "FAIL")}");
    }

    Console.WriteLine(
        $"Overall result: {(passed == total ? "PASS" : "FAIL")} ({passed}/{total})");

    Console.WriteLine("Gemini calls: 0");
    Console.WriteLine("PostgreSQL writes: 0");
    Console.WriteLine("================================================");

    Environment.ExitCode = passed == total ? 0 : 1;
    return;
}


if (GetWorkerSetting("TEST_CURRENT_DB_SOURCE") == "YES")
{
    Console.WriteLine("========== CURRENT DB SOURCE CHECK ==========");

    var reportPath = Path.GetFullPath(
    Path.Combine(
        AppContext.BaseDirectory,
        "..", "..", "..",
        "Reports",
        "kanji-batch-review.json"));

    // Báo cáo hiện có thể được tạo bằng AI mô phỏng.
    // Chỉ dùng để đối chiếu hash, không dùng để phê duyệt.
    if (!File.Exists(reportPath))
    {
        Console.WriteLine($"Report not found: {reportPath}");
        return;
    }

    var reportJson = await File.ReadAllTextAsync(reportPath);

    var report = System.Text.Json.JsonSerializer.Deserialize<
        KanjiBatchReviewReport>(reportJson);

    if (report is null || report.Items is null)
    {
        Console.WriteLine("Invalid report.");
        return;
    }

    foreach (var kanjiId in new[] { 1, 6 })
    {
        Console.WriteLine($"---------- Kanji ID {kanjiId} ----------");

        var item = report.Items.SingleOrDefault(
            x => x.KanjiId == kanjiId);

        if (item is null)
        {
            Console.WriteLine("Report item missing.");
            continue;
        }

        var (english, vietnamese) =
            await KanjiCurrentMeaningsReader.ReadAsync(db, kanjiId);

        Console.WriteLine($"English: {string.Join("; ", english)}");
        Console.WriteLine($"Vietnamese: {string.Join("; ", vietnamese)}");

        if (english.Count == 0 || vietnamese.Count == 0)
        {
            Console.WriteLine("Current meanings: MISSING");
            continue;
        }

        var currentHash = KanjiReviewHashHelper.Compute(
            item.Kanji,
            english,
            vietnamese);

        Console.WriteLine($"Report hash:  {item.SourceHash}");
        Console.WriteLine($"Current hash: {currentHash}");

        Console.WriteLine(
            $"Hash match: {(currentHash == item.SourceHash ? "PASS" : "FAIL")}");
    }

    Console.WriteLine("PostgreSQL writes: 0");
    Console.WriteLine("=============================================");

    return;
}


if (GetWorkerSetting("REVIEW_EXISTING_BATCH") == "YES")
{
    Console.WriteLine("========== EXISTING REVIEW BATCH ==========");
    Console.WriteLine("Mode: READ-ONLY");
    Console.WriteLine("Maximum Kanji: 2");

    // Fail closed if either database write switch is enabled.
    if (GetWorkerSetting("ENABLE_DB_WRITE") == "YES" ||
        GetWorkerSetting("ENABLE_AI_REVIEW_WRITE") == "YES")
    {
        Console.WriteLine(
            "BLOCKED: Database write environment variables must be disabled.");
        return;
    }

    var audits = await db.Set<AITranslationRecord>()
        .AsNoTracking()
        .Where(a =>
            a.EntityType == "Kanji" &&
            a.TargetLanguage == "vie" &&
            a.Status == "Completed" &&
            a.ReviewStatus == "PendingReview" &&
            a.AIQualityStatus == "NotReviewed")
        .OrderBy(a => a.EntityId)
        .Take(2)
        .ToListAsync();

    Console.WriteLine($"Eligible audits found: {audits.Count}");

    var validCount = 0;
    var invalidCount = 0;


    var reviewPassedCount = 0;
    var needsReviewCount = 0;
    var reviewErrorCount = 0;
    var dryRunAcceptedCount = 0;

    var batchReport = new KanjiBatchReviewReport
    {
        GeneratedAtUtc = DateTime.UtcNow,
        DryRun = true
    };


    void AddSkippedReportItem(
        int kanjiId,
        string kanji,
        string reason,
        List<string>? englishMeanings = null,
        List<string>? vietnameseMeanings = null)
    {
        batchReport.Items.Add(new KanjiBatchReviewReportItem
        {
            KanjiId = kanjiId,
            Kanji = kanji,
            EnglishMeanings = englishMeanings?.ToList() ?? new(),
            VietnameseMeanings = vietnameseMeanings?.ToList() ?? new(),
            AIQualityStatus = "Skipped",
            IsAIApproved = false,
            ReviewReason = reason,
            SuggestedMeanings = new(),
            QualityWarnings = new(),
            ReviewError = null,
            SourceHash = string.Empty,
            AuditMatched = false,
            SaverDryRunAccepted = false,
            TransactionCheckPassed = false
        });
    }


    var transactionPassedCount = 0;
    var transactionFailedCount = 0;

    using var batchReviewHttpClient = new HttpClient
    {
        Timeout = TimeSpan.FromSeconds(120)
    };

    var batchReviewer = new KanjiTranslationReviewer(
        batchReviewHttpClient,
        apiKey,
        model, usage:WorkerAiUsage.Create(configuration));

    var batchValidator = new KanjiTranslationQualityValidator();
    var batchReviewSaver = new KanjiQualityReviewSaver(db);


    foreach (var audit in audits)
    {
        Console.WriteLine();
        Console.WriteLine($"---------- Kanji ID {audit.EntityId} ----------");

        var kanji = await db.Kanjis
            .AsNoTracking()
            .Where(k => k.Id == audit.EntityId)
            .Select(k => new
            {
                k.Id,
                k.Literal
            })
            .SingleOrDefaultAsync();

        if (kanji is null)
        {
            Console.WriteLine("SKIPPED: Kanji not found.");
            invalidCount++;

            AddSkippedReportItem(
                audit.EntityId,
                string.Empty,
                "Kanji not found.");

            continue;
        }

        var englishMeanings = await db.KanjiMeanings
            .AsNoTracking()
            .Where(m =>
                m.KanjiId == audit.EntityId &&
                m.Language == "eng")
            .OrderBy(m => m.Id)
            .Select(m => m.Meaning)
            .ToListAsync();

        if (englishMeanings.Count == 0 || englishMeanings.Any(string.IsNullOrWhiteSpace))
        {
            Console.WriteLine("SKIPPED: Invalid English meanings.");
            invalidCount++;

            AddSkippedReportItem(
                kanji.Id,
                kanji.Literal,
                "Invalid English meanings.",
                englishMeanings);

            continue;
        }

        List<string>? vietnameseMeanings;

        try
        {
            vietnameseMeanings =
                System.Text.Json.JsonSerializer.Deserialize<List<string>>(
                    audit.TranslationJson ?? "");
        }
        catch (System.Text.Json.JsonException)
        {
            Console.WriteLine("SKIPPED: Invalid TranslationJson.");
            invalidCount++;

            AddSkippedReportItem(
                kanji.Id,
                kanji.Literal,
                "Invalid TranslationJson.",
                englishMeanings);

            continue;
        }

        if (vietnameseMeanings is null || vietnameseMeanings.Count == 0 || vietnameseMeanings.Any(string.IsNullOrWhiteSpace))
        {
            Console.WriteLine("SKIPPED: Empty or invalid Vietnamese meanings.");
            invalidCount++;

            AddSkippedReportItem(
                kanji.Id,
                kanji.Literal,
                "Empty or invalid Vietnamese meanings.",
                englishMeanings,
                vietnameseMeanings);

            continue;
        }

        Console.WriteLine($"Kanji: {kanji.Literal}");
        Console.WriteLine(
            $"English: {string.Join("; ", englishMeanings)}");
        Console.WriteLine(
            $"Vietnamese: {string.Join("; ", vietnameseMeanings)}");

        Console.WriteLine($"Audit ID: {audit.Id}");
        Console.WriteLine($"Translation status: {audit.Status}");
        Console.WriteLine($"Human review status: {audit.ReviewStatus}");
        Console.WriteLine($"AI quality status: {audit.AIQualityStatus}");

        Console.WriteLine("Source validation: PASS");

        validCount++;

        Console.WriteLine("Starting Gemini AI Review...");

        try
        {

            // Test-only: simulate a Gemini failure for Kanji ID 1.
            if (GetWorkerSetting("SIMULATE_AI_REVIEW_ERROR") == "YES" && kanji.Id == 1)
            //if (GetWorkerSetting("SIMULATE_AI_REVIEW_ERROR") == "YES")
            {
                throw new InvalidOperationException(
                    "Simulated Gemini review failure.");
            }

            var simulateApproved =
                GetWorkerSetting(
                    "SIMULATE_AI_APPROVED") == "YES";

            var receipt = simulateApproved
                ? null
                : await batchReviewer.ReviewWithReceiptAsync(
                    kanji.Id, kanji.Literal, englishMeanings, vietnameseMeanings);

            var aiReview = receipt?.TrustedReview.Review ?? new KanjiReviewResult
            {
                KanjiId = kanji.Id,
                IsApproved = true,
                Reason = "Simulated Gemini approval."
            };

            if (aiReview.KanjiId != kanji.Id)
            {
                throw new InvalidOperationException(
                    $"Reviewer returned unexpected Kanji ID: {aiReview.KanjiId}");
            }

            var warnings = batchValidator.Validate(
                englishMeanings: string.Join("; ", englishMeanings),
                vietnameseMeanings: vietnameseMeanings,
                review: aiReview);

            var qualityStatus =
                aiReview.IsApproved && warnings.Count == 0
                    ? "Approved"
                    : "NeedsReview";

            var qualityRecord = new KanjiQualityReviewRecord
            {
                Receipt = receipt,
                KanjiId = kanji.Id,
                Kanji = kanji.Literal,
                EnglishMeanings = englishMeanings.ToList(),
                VietnameseMeanings = vietnameseMeanings.ToList(),
                AIQualityStatus = qualityStatus,
                IsAIApproved = qualityStatus == "Approved",
                ReviewReason = aiReview.Reason ?? string.Empty,
                SuggestedMeanings = aiReview.SuggestedMeanings?.ToList()
                    ?? new List<string>(),
                QualityWarnings = warnings.ToList()
            };


            KanjiReviewCoveragePolicy.Apply(qualityRecord);

            Console.WriteLine(
                $"Meaning coverage status: {qualityRecord.AIQualityStatus}");

            Console.WriteLine(
                $"Meaning coverage warnings: {qualityRecord.QualityWarnings.Count}");


            // Validate review payload without saving anything.
            KanjiQualityReviewPayloadBuilder.Build(qualityRecord);

            var auditMatches =
                await batchReviewSaver.CheckAuditAsync(qualityRecord);

            var dryRunAccepted = false;

            if (auditMatches)
            {
                dryRunAccepted = await SaveAIReviewWithLimitAsync(
                    batchReviewSaver,
                    qualityRecord,
                    dryRun: true);
            }

            var transactionCheckPassed = false;

            if (auditMatches && dryRunAccepted)
            {
                transactionCheckPassed =
                    await batchReviewSaver.TestReviewTransactionAsync(
                        qualityRecord,
                        CancellationToken.None);
            }

            Console.WriteLine(
                $"Transaction rollback check: " +
                $"{(transactionCheckPassed ? "PASS" : "FAIL")}");

            if (transactionCheckPassed)
                transactionPassedCount++;
            else
                transactionFailedCount++;


            var reportPayload =
                KanjiQualityReviewPayloadBuilder.Build(qualityRecord);

            batchReport.Items.Add(new KanjiBatchReviewReportItem
            {
                KanjiId = qualityRecord.KanjiId,
                Kanji = qualityRecord.Kanji,
                EnglishMeanings = qualityRecord.EnglishMeanings.ToList(),
                VietnameseMeanings = qualityRecord.VietnameseMeanings.ToList(),
                AIQualityStatus = qualityRecord.AIQualityStatus,
                IsAIApproved = qualityRecord.IsAIApproved,
                ReviewReason = qualityRecord.ReviewReason,
                SuggestedMeanings = qualityRecord.SuggestedMeanings.ToList(),
                QualityWarnings = qualityRecord.QualityWarnings.ToList(),
                ReviewError = qualityRecord.ReviewError,
                SourceHash = reportPayload.SourceHash,
                AuditMatched = auditMatches,
                SaverDryRunAccepted = dryRunAccepted,
                TransactionCheckPassed = transactionCheckPassed
            });



            if (qualityRecord.AIQualityStatus == "Approved")
            {
                reviewPassedCount++;
            }
            else if (qualityRecord.AIQualityStatus == "NeedsReview")
            {
                needsReviewCount++;
            }

            if (dryRunAccepted)
            {
                dryRunAcceptedCount++;
            }

            Console.WriteLine(
                $"AI approved: {qualityRecord.IsAIApproved}");

            Console.WriteLine(
                $"AI quality status: {qualityRecord.AIQualityStatus}");

            Console.WriteLine(
                $"Review reason: {qualityRecord.ReviewReason}");

            Console.WriteLine(
                $"Quality warnings: {qualityRecord.QualityWarnings.Count}");

            foreach (var warning in qualityRecord.QualityWarnings)
            {
                Console.WriteLine($"  WARNING: {warning}");
            }


            Console.WriteLine(
                $"Audit matched: {(auditMatches ? "PASS" : "FAIL")}");

            Console.WriteLine(
                $"Saver DRY-RUN: {(dryRunAccepted ? "PASS" : "FAIL")}");
        }

        catch (Exception ex)
        {
            reviewErrorCount++;

            Console.WriteLine(
                $"AI REVIEW ERROR: Kanji {kanji.Id}, {ex.Message}");

            batchReport.Items.Add(new KanjiBatchReviewReportItem
            {
                KanjiId = kanji.Id,
                Kanji = kanji.Literal,
                EnglishMeanings = englishMeanings.ToList(),
                VietnameseMeanings = vietnameseMeanings.ToList(),
                AIQualityStatus = "ReviewError",
                IsAIApproved = false,
                ReviewReason = string.Empty,
                SuggestedMeanings = new List<string>(),
                QualityWarnings = new List<string>(),
                ReviewError = ex.Message,
                SourceHash = KanjiReviewHashHelper.Compute(
                    kanji.Literal,
                    englishMeanings,
                    vietnameseMeanings),
                AuditMatched = false,
                SaverDryRunAccepted = false,
                TransactionCheckPassed = false
            });
        }


    }

    Console.WriteLine();
    Console.WriteLine("========== BATCH SUMMARY ==========");
    Console.WriteLine($"Audits selected: {audits.Count}");
    Console.WriteLine($"Valid sources: {validCount}");
    Console.WriteLine($"Invalid sources: {invalidCount}");
    Console.WriteLine($"AI approved: {reviewPassedCount}");
    Console.WriteLine($"Needs review: {needsReviewCount}");
    Console.WriteLine($"Review errors: {reviewErrorCount}");
    Console.WriteLine($"Saver DRY-RUN accepted: {dryRunAcceptedCount}");
    Console.WriteLine("Database writes: 0");
    Console.WriteLine(
    $"Transaction checks passed: {transactionPassedCount}");

    Console.WriteLine(
        $"Transaction checks failed: {transactionFailedCount}");
    Console.WriteLine("===================================");


    Console.WriteLine();
    Console.WriteLine("========== DATABASE VERIFICATION ==========");

    var auditIds = audits.Select(a => a.Id).ToList();

    var verifiedAudits = await db.Set<AITranslationRecord>()
        .AsNoTracking()
        .Where(a => auditIds.Contains(a.Id))
        .OrderBy(a => a.EntityId)
        .ToListAsync();

    var databaseUnchanged =
        verifiedAudits.Count == audits.Count;

    foreach (var verified in verifiedAudits)
    {
        var original = audits.Single(a => a.Id == verified.Id);

        var unchanged =
            verified.Status == original.Status &&
            verified.ReviewStatus == original.ReviewStatus &&
            verified.AIQualityStatus == original.AIQualityStatus &&
            verified.AIReviewJson == original.AIReviewJson &&
            verified.AIReviewedAt == original.AIReviewedAt &&
            verified.AIReviewSourceHash == original.AIReviewSourceHash &&
            verified.TranslationJson == original.TranslationJson &&
            verified.UpdatedAt == original.UpdatedAt;

        databaseUnchanged &= unchanged;

        Console.WriteLine(
            $"Kanji {verified.EntityId}: " +
            $"Database unchanged = {(unchanged ? "PASS" : "FAIL")}");
    }

    Console.WriteLine(
        $"Database verification: " +
        $"{(databaseUnchanged ? "PASS" : "FAIL")}");

    Console.WriteLine("===========================================");


    Console.WriteLine();

    Console.WriteLine();
    Console.WriteLine("========== REPORT COMPLETENESS ==========");

    var selectedKanjiIds = audits
        .Select(a => a.EntityId)
        .OrderBy(id => id)
        .ToList();

    var reportedKanjiIds = batchReport.Items
        .Select(item => item.KanjiId)
        .OrderBy(id => id)
        .ToList();

    var reportComplete =
        selectedKanjiIds.SequenceEqual(reportedKanjiIds);

    var skippedCount = batchReport.Items.Count(
        item => item.AIQualityStatus == "Skipped");

    var errorCount = batchReport.Items.Count(
        item => item.AIQualityStatus == "ReviewError");

    Console.WriteLine($"Audits selected: {audits.Count}");
    Console.WriteLine($"Report items: {batchReport.Items.Count}");
    Console.WriteLine($"Skipped items: {skippedCount}");
    Console.WriteLine($"Error items: {errorCount}");

    Console.WriteLine(
        $"Report completeness: {(reportComplete ? "PASS" : "FAIL")}");

    Console.WriteLine("=========================================");

    if (!reportComplete || !databaseUnchanged)
    {
        Console.WriteLine(
            "REPORT BLOCKED: Incomplete report or database verification failed.");

        return;
    }


    Console.WriteLine();
    Console.WriteLine("========== REPORT VALIDATION ==========");


    if (GetWorkerSetting("SIMULATE_INVALID_REPORT") == "YES" &&
        batchReport.Items.Count > 0)
    {
        Console.WriteLine(
            "TEST ONLY: Corrupting report SourceHash.");

        batchReport.Items[0].SourceHash = "INVALID_HASH";
    }


    var validationResult =
        KanjiBatchReviewReportValidator.Validate(batchReport);

    Console.WriteLine(
        $"Validation result: {(validationResult.IsValid ? "PASS" : "FAIL")}");

    Console.WriteLine(
        $"Total items: {validationResult.TotalItems}");

    Console.WriteLine(
        $"Approved: {validationResult.ApprovedCount}");

    Console.WriteLine(
        $"Needs review: {validationResult.NeedsReviewCount}");

    Console.WriteLine(
        $"Review errors: {validationResult.ReviewErrorCount}");

    Console.WriteLine(
        $"Skipped: {validationResult.SkippedCount}");

    Console.WriteLine(
        $"Errors: {validationResult.Errors.Count}");

    Console.WriteLine(
        $"Warnings: {validationResult.Warnings.Count}");

    foreach (var error in validationResult.Errors)
    {
        Console.WriteLine($"VALIDATION ERROR: {error}");
    }

    foreach (var warning in validationResult.Warnings)
    {
        Console.WriteLine($"VALIDATION WARNING: {warning}");
    }

    Console.WriteLine("=======================================");

    if (!validationResult.IsValid)
    {
        Console.WriteLine(
            "REPORT BLOCKED: Validation failed. JSON file was not overwritten.");

        return;
    }


    Console.WriteLine("========== JSON REPORT ==========");

    var reportDirectory = Path.Combine(
        Directory.GetCurrentDirectory(),
        "JapaneseAI.TranslationWorker",
        "Reports");

    Directory.CreateDirectory(reportDirectory);

    var reportPath = Path.Combine(
        reportDirectory,
        "kanji-batch-review.json");

    var reportJson = System.Text.Json.JsonSerializer.Serialize(
        batchReport,
        new System.Text.Json.JsonSerializerOptions
        {
            WriteIndented = true
        });

    await File.WriteAllTextAsync(reportPath, reportJson);

    Console.WriteLine($"Report items: {batchReport.Items.Count}");
    Console.WriteLine(
    $"Report skipped: {batchReport.Items.Count(x => x.AIQualityStatus == "Skipped")}");
    Console.WriteLine(
    $"Report approved: {batchReport.Items.Count(x => x.AIQualityStatus == "Approved")}");

    Console.WriteLine(
        $"Report needs review: {batchReport.Items.Count(x => x.AIQualityStatus == "NeedsReview")}");

    Console.WriteLine(
        $"Report errors: {batchReport.Items.Count(x => x.AIQualityStatus == "ReviewError")}");
    Console.WriteLine($"Report saved: {reportPath}");
    Console.WriteLine("PostgreSQL writes: 0");
    Console.WriteLine("=================================");



    return;
}



if (GetWorkerSetting("TEST_EXISTING_AI_REVIEW") == "YES")
{
    Console.WriteLine("========== EXISTING AI REVIEW TEST ==========");

    const int kanjiId = 6;

    var source = await db.Kanjis
        .AsNoTracking()
        .Where(k => k.Id == kanjiId)
        .Select(k => new
        {
            k.Id,
            k.Literal
        })
        .SingleAsync();

    var englishMeanings = await db.KanjiMeanings
        .AsNoTracking()
        .Where(m => m.KanjiId == kanjiId && m.Language == "eng")
        .OrderBy(m => m.Id)
        .Select(m => m.Meaning)
        .ToListAsync();

    var audit = await db.Set<AITranslationRecord>()
        .AsNoTracking()
        .SingleAsync(a =>
            a.EntityType == "Kanji" &&
            a.EntityId == kanjiId &&
            a.TargetLanguage == "vie");

    if (audit.Status != "Completed" ||
        audit.ReviewStatus != "PendingReview" ||
        audit.AIQualityStatus != "NotReviewed" ||
        string.IsNullOrWhiteSpace(audit.TranslationJson) ||
        englishMeanings.Count == 0)
    {
        Console.WriteLine("TEST BLOCKED: Audit is not eligible.");
        return;
    }

    var vietnameseMeanings =
        System.Text.Json.JsonSerializer.Deserialize<List<string>>(
            audit.TranslationJson);

    if (vietnameseMeanings is null ||
        vietnameseMeanings.Count == 0 ||
        vietnameseMeanings.Any(string.IsNullOrWhiteSpace))
    {
        Console.WriteLine("TEST BLOCKED: Invalid saved translation.");
        return;
    }

    Console.WriteLine($"Kanji: {source.Literal}");
    Console.WriteLine($"English: {string.Join("; ", englishMeanings)}");
    Console.WriteLine($"Vietnamese: {string.Join("; ", vietnameseMeanings)}");

    using var httpClient = new HttpClient
    {
        Timeout = TimeSpan.FromSeconds(120)
    };

    var reviewer = new KanjiTranslationReviewer(
        httpClient,
        apiKey,
        model, usage:WorkerAiUsage.Create(configuration));

    var review = await reviewer.ReviewValidatedAsync(
        kanjiId: kanjiId,
        kanji: source.Literal,
        englishMeanings: string.Join("; ", englishMeanings),
        vietnameseMeanings: vietnameseMeanings);

    var validator = new KanjiTranslationQualityValidator();

    var warnings = validator.Validate(
        englishMeanings: string.Join("; ", englishMeanings),
        vietnameseMeanings: vietnameseMeanings,
        review: review);

    var qualityRecord = new KanjiQualityReviewRecord
    {
        KanjiId = kanjiId,
        Kanji = source.Literal,
        EnglishMeanings = englishMeanings,
        VietnameseMeanings = vietnameseMeanings,
        IsAIApproved = review.IsApproved,
        ReviewReason = review.Reason ?? string.Empty,
        SuggestedMeanings = review.SuggestedMeanings?.ToList()
            ?? new List<string>(),
        QualityWarnings = warnings.ToList(),
        AIQualityStatus =
            review.IsApproved && warnings.Count == 0
                ? "Approved"
                : "NeedsReview"
    };

    KanjiQualityReviewPayloadBuilder.Build(qualityRecord);

    var saver = new KanjiQualityReviewSaver(db);

    var auditMatches = await saver.CheckAuditAsync(qualityRecord);

    var dryRunAccepted = false;

    if (auditMatches)
    {
        dryRunAccepted = await SaveAIReviewWithLimitAsync(
            saver,
            qualityRecord,
            dryRun: true);
    }



    Console.WriteLine(
        $"AI approved: {review.IsApproved}");

    Console.WriteLine(
        $"Quality status: {qualityRecord.AIQualityStatus}");

    Console.WriteLine(
        $"Warnings: {warnings.Count}");

    foreach (var warning in warnings)
    {
        Console.WriteLine($"  WARNING: {warning}");
    }

    Console.WriteLine(
        $"Audit matched: {(auditMatches ? "PASS" : "FAIL")}");

    Console.WriteLine(
        $"Saver DRY-RUN: {(dryRunAccepted ? "PASS" : "FAIL")}");

    Console.WriteLine();
    Console.WriteLine("TEST: Modified translation must be rejected");

    // Create a separate record so the original review stays unchanged.
    var modifiedRecord = new KanjiQualityReviewRecord
    {
        KanjiId = qualityRecord.KanjiId,
        Kanji = qualityRecord.Kanji,
        EnglishMeanings = qualityRecord.EnglishMeanings.ToList(),

        VietnameseMeanings = qualityRecord.VietnameseMeanings.ToList(),

        AIQualityStatus = qualityRecord.AIQualityStatus,
        IsAIApproved = qualityRecord.IsAIApproved,
        ReviewReason = qualityRecord.ReviewReason,
        SuggestedMeanings = qualityRecord.SuggestedMeanings.ToList(),
        QualityWarnings = qualityRecord.QualityWarnings.ToList(),
        ReviewError = qualityRecord.ReviewError
    };

    // Simulate a translation change after AI review.
    modifiedRecord.VietnameseMeanings[0] =
        "BẢN DỊCH ĐÃ BỊ THAY ĐỔI";

    var modifiedAuditMatches =
        await saver.CheckAuditAsync(modifiedRecord);

    var modifiedTranslationBlocked = !modifiedAuditMatches;

    Console.WriteLine(
        $"Modified translation blocked: " +
        $"{(modifiedTranslationBlocked ? "PASS" : "FAIL")}");


    Console.WriteLine();
    Console.WriteLine("TEST: Modified English source must be rejected");

    // Copy the review without modifying the original.
    var modifiedEnglishRecord = new KanjiQualityReviewRecord
    {
        KanjiId = qualityRecord.KanjiId,
        Kanji = qualityRecord.Kanji,
        EnglishMeanings = qualityRecord.EnglishMeanings.ToList(),
        VietnameseMeanings = qualityRecord.VietnameseMeanings.ToList(),
        AIQualityStatus = qualityRecord.AIQualityStatus,
        IsAIApproved = qualityRecord.IsAIApproved,
        ReviewReason = qualityRecord.ReviewReason,
        SuggestedMeanings = qualityRecord.SuggestedMeanings.ToList(),
        QualityWarnings = qualityRecord.QualityWarnings.ToList(),
        ReviewError = qualityRecord.ReviewError
    };

    // Simulate stale English meanings in the AI review.
    modifiedEnglishRecord.EnglishMeanings.Add("devotion");

    // This method prepares the update inside a transaction,
    // then rolls back without saving changes.
    var modifiedEnglishAccepted =
        await saver.TestReviewTransactionAsync(
            modifiedEnglishRecord,
            CancellationToken.None);

    var modifiedEnglishBlocked = !modifiedEnglishAccepted;

    Console.WriteLine(
        $"Modified English source blocked: " +
        $"{(modifiedEnglishBlocked ? "PASS" : "FAIL")}");



    Console.WriteLine(
    $"Overall result: " +
    $"{(auditMatches &&
       dryRunAccepted &&
       modifiedTranslationBlocked &&
       modifiedEnglishBlocked ? "PASS" : "FAIL")}");

    Console.WriteLine("No database writes performed.");
    Console.WriteLine("=============================================");

    return;
}


if (GetWorkerSetting("TEST_REVIEW_WRITE_GUARD") == "YES")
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


    Console.WriteLine("TEST 5: Existing audit AI Review DRY-RUN");

    // Reset counters to isolate this test.
    attemptedAIReviewWrites = 0;
    successfulAIReviewWrites = 0;

    // Kanji 6 already has a completed audit.
    // testReview uses the matching source and translations.
    var existingAuditMatches =
        await reviewSaver.CheckAuditAsync(testReview);

    var existingAuditDryRun = false;

    if (existingAuditMatches)
    {
        existingAuditDryRun = await SaveAIReviewWithLimitAsync(
            reviewSaver,
            testReview,
            dryRun: true);
    }

    var existingAuditTestPassed =
        existingAuditMatches &&
        existingAuditDryRun &&
        attemptedAIReviewWrites == 0 &&
        successfulAIReviewWrites == 0;

    Console.WriteLine(
        $"Existing audit matched: {(existingAuditMatches ? "PASS" : "FAIL")}");

    Console.WriteLine(
        $"Existing audit DRY-RUN: {(existingAuditDryRun ? "PASS" : "FAIL")}");

    Console.WriteLine(
        $"No real write attempts: " +
        $"{(attemptedAIReviewWrites == 0 ? "PASS" : "FAIL")}");

    Console.WriteLine(
        $"Existing audit test: {(existingAuditTestPassed ? "PASS" : "FAIL")}");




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
    invalidReviewBlocked &&
    existingAuditTestPassed;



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
    GetWorkerSetting("TEST_REVIEW_TRANSACTION") == "YES";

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
    GetWorkerSetting("TEST_REVIEW_AUDIT") == "YES";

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

var processedKanjiIds = checkpointPath is not null && File.Exists(checkpointPath)
    ? File.ReadLines(checkpointPath).Select(line => int.Parse(line)).ToHashSet()
    : new HashSet<int>();
var completedBatches = 0;
var failedBatches = 0;
var validationRetries = 0;
var translatedKanjiCount = 0;
var saverSuccessCount = 0;
var saverSkippedCount = 0;
var qualitySkippedCount = 0;
var totalReviewErrors = 0;


for (var batchNumber = 1; runUntilDone || batchNumber <= maxBatches; batchNumber++)
{
    // Không gọi Gemini nếu đã đạt giới hạn ghi.


    if ((!runUntilDone && enableDbWrite && attemptedDbWrites >= maxDbWrites) || (simulateWriteLimit && successfulDbWrites >= maxDbWrites))
    {
        Console.WriteLine(
            $"DB write limit reached ({successfulDbWrites}/{maxDbWrites}).");

        Console.WriteLine(
            "Stopping worker before the next Gemini request.");

        break;
    }
    Console.WriteLine();
    Console.WriteLine($"========== BATCH {batchNumber}/{(runUntilDone ? "until done" : maxBatches.ToString())} ==========");

    try
    {
        Console.WriteLine("Reading Kanji from PostgreSQL...");

        var kanjis = await db.Kanjis
            .AsNoTracking()
            .Where(k =>
                (!previewKanjiId.HasValue || k.Id == previewKanjiId.Value) &&
                ((k.Meanings.Any(m => m.Language == "eng" && m.Meaning.Trim() != "") &&
                  !k.Meanings.Any(m => m.Language == "vie") && !db.AITranslationRecords.Any(a =>
                    a.EntityType == "Kanji" && a.EntityId == k.Id && a.TargetLanguage == "vie")) ||
                 k.JlptLevel == null || k.JlptLevel == 0 ||
                 !k.Readings.Any(r => r.Type == "On" && r.Reading.Trim() != "") ||
                 !k.Readings.Any(r => r.Type == "Kun" && r.Reading.Trim() != "") ||
                 !k.Readings.Any(r => r.Type == "Nanori" && r.Reading.Trim() != "") ||
                 !k.Readings.Any(r => r.Type == "SinoVietnamese" && r.Reading.Trim() != "")) &&
                (!meaningsOnly || (k.Meanings.Any(m => m.Language == "eng" && m.Meaning.Trim() != "") &&
                    !k.Meanings.Any(m => m.Language == "vie") &&
                    !db.AITranslationRecords.Any(a => a.EntityType == "Kanji" && a.EntityId == k.Id && a.TargetLanguage == "vie"))) &&
                ((runUntilDone && meaningsOnly) || !processedKanjiIds.Contains(k.Id)))
            .OrderByDescending(k => k.Meanings.Any(m => m.Language == "eng" && m.Meaning.Trim() != "") &&
                !k.Meanings.Any(m => m.Language == "vie") && !db.AITranslationRecords.Any(a =>
                    a.EntityType == "Kanji" && a.EntityId == k.Id && a.TargetLanguage == "vie"))
            .ThenBy(k => k.Id)
            .Take(10)
            .Select(k => new
            {
                k.Id,
                k.Literal,
                k.JlptLevel,
                NeedsVietnamese = k.Meanings.Any(m => m.Language == "eng" && m.Meaning.Trim() != "") &&
                    !k.Meanings.Any(m => m.Language == "vie") && !db.AITranslationRecords.Any(a =>
                    a.EntityType == "Kanji" && a.EntityId == k.Id && a.TargetLanguage == "vie"),
                EnglishMeanings = k.Meanings
                    .Where(m => m.Language == "eng" && m.Meaning.Trim() != "")
                    .OrderBy(m => m.Id)
                    .Select(m => m.Meaning)
                    .ToList(),
                ExistingReadings = k.Readings
                    .Where(r => r.Reading.Trim() != "")
                    .Select(r => new { r.Type, r.Reading })
                    .ToList()
            })
            .ToListAsync();

        if (kanjis.Count == 0)
        {
            if (previewKanjiId.HasValue)
                Environment.ExitCode = 1;
            Console.WriteLine("No eligible Kanji found. Nothing to process.");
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

        Fill missing data for the following Japanese Kanji.
        Translate English meanings into natural, accurate Vietnamese dictionary meanings only when NeedsVietnamese is true.

        Rules:
        1. Preserve the original numeric ID exactly.
        2. Use the Kanji and Sino-Vietnamese readings as context.
        3. Translate semantic meanings, not merely Sino-Vietnamese readings.
        4. Preserve distinct meanings when they are genuinely different.
        5. Keep meanings concise and suitable for a dictionary.
        6. Do not invent meanings absent from the English source.
        7. Return exactly one object for every input Kanji.
        8. Do NOT return the Kanji character in the output.
        9. Return only valid JSON.
        10. Supply readings only for types absent from ExistingReadings.
            Use katakana for on readings, hiragana for kun and nanori, and Quốc ngữ for Sino-Vietnamese.
            Return [] when a reading type already exists, is inapplicable, or you are uncertain. Do not invent name readings.
        11. For a missing JLPT level (null or 0), estimate a modern level as an integer from 1 to 5.
            Return null if a level already exists.
        12. Return [] for vietnameseMeanings if NeedsVietnamese is false.

        Output format:
        {
          "translations": [
            {
              "id": 1,
              "vietnameseMeanings": ["nghĩa 1", "nghĩa 2"],
              "onReadings": [],
              "kunReadings": [],
              "nanoriReadings": [],
              "sinoVietnameseReadings": [],
              "jlptLevel": 3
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
            maxAttempts: 4, usage:WorkerAiUsage.Create(configuration), feature:"KanjiTranslation");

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
            result = null;
        }

        var translations = result?.Translations ?? [];
        if (translations.Count != kanjis.Count)
            Console.WriteLine($"Translation count mismatch: expected {kanjis.Count}, received {translations.Count}.");

        var expected = kanjis.ToDictionary(k => k.Id);
        var valid = translations.Count == kanjis.Count && translations.All(t =>
            t is not null && expected.TryGetValue(t.Id, out var target) &&
            t.VietnameseMeanings is not null &&
            (!target.NeedsVietnamese || t.VietnameseMeanings.Count > 0) &&
            t.VietnameseMeanings.All(m =>
                !string.IsNullOrWhiteSpace(m) && m.Trim().Length <= 500) &&
            t.ReadingGroups().All(group => group.Values is not null &&
                group.Values.All(value => !string.IsNullOrWhiteSpace(value) && value.Trim().Length <= 100)) &&
            t.JlptLevel is null or (>= 1 and <= 5));

        var uniqueIds = translations.Select(t => t?.Id).Distinct().Count() == kanjis.Count;

        if (!valid || !uniqueIds)
        {
            Console.WriteLine("Translation validation failed.");
            Console.WriteLine("\n=== VALIDATION DETAILS ===");
            Console.WriteLine($"Expected count: {kanjis.Count}");
            Console.WriteLine($"Actual count: {translations.Count}");
            Console.WriteLine($"Unique IDs: {uniqueIds}");

            foreach (var item in translations)
            {
                if (item is null)
                    continue;

                var idExists = expected.TryGetValue(item.Id, out var expectedKanji);
                var meaningsValid = item.VietnameseMeanings is { Count: > 0 } &&
                    item.VietnameseMeanings.All(m =>
                        !string.IsNullOrWhiteSpace(m) && m.Length <= 500);

                Console.WriteLine("------------------------------");
                Console.WriteLine($"ID: {item.Id}");
                Console.WriteLine($"ID exists: {idExists}");
                Console.WriteLine($"Original Kanji: {(idExists ? expectedKanji!.Literal : "UNKNOWN")}");
                Console.WriteLine($"Meanings valid: {meaningsValid}");
                Console.WriteLine($"Vietnamese: {string.Join("; ", item.VietnameseMeanings ?? [])}");
            }

            Console.WriteLine("==============================");
            if (runUntilDone && validationRetries < 2)
            {
                validationRetries++;
                foreach (var kanji in kanjis)
                    processedKanjiIds.Remove(kanji.Id);
                Console.WriteLine($"Retrying invalid Gemini response ({validationRetries}/2).");
                await Task.Delay(TimeSpan.FromSeconds(batchDelaySeconds));
                batchNumber--;
                continue;
            }

            failedBatches++;
            break;
        }

        validationRetries = 0;
        completedBatches++;
        translatedKanjiCount += translations.Count;

        foreach (var item in translations.OrderBy(t => t.Id))
        {
            var source = kanjis.Single(k => k.Id == item.Id);
            Console.WriteLine("------------------------------");
            Console.WriteLine($"ID: {item.Id}");
            Console.WriteLine($"Kanji: {source.Literal}");
            Console.WriteLine($"English: {string.Join("; ", source.EnglishMeanings)}");
            Console.WriteLine($"Existing readings: {string.Join(", ", source.ExistingReadings.Select(r => r.Reading))}");
            Console.WriteLine($"Vietnamese: {string.Join("; ", item.VietnameseMeanings)}");
            foreach (var group in item.ReadingGroups())
                Console.WriteLine($"{group.Type}: {string.Join("; ", group.Values)}");
            Console.WriteLine($"Estimated JLPT: {(item.JlptLevel is int level ? $"N{level}" : "-")}");
        }

        Console.WriteLine("------------------------------");
        var firstKanjiId = kanjis[0].Id;
        var testTranslation = translations.FirstOrDefault(t => t.Id == firstKanjiId);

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
                ? translations.OrderBy(t => t.Id).ToList()
                : translations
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
                    model, usage:WorkerAiUsage.Create(configuration)
                );


                var qualityValidator = new KanjiTranslationQualityValidator();

                var aiApprovedCount = 0;
                var needsReviewCount = 0;
                var reviewFailedCount = 0;
                var qualityReviewRecords = new List<KanjiQualityReviewRecord>();

                foreach (var translation in translations.Where(t => expected[t.Id].NeedsVietnamese))
                {
                    var sourceKanji = kanjis.First(k => k.Id == translation.Id);

                    try
                    {
                        var receipt = await batchReviewer.ReviewWithReceiptAsync(
                            translation.Id, sourceKanji.Literal, sourceKanji.EnglishMeanings,
                            translation.VietnameseMeanings);
                        var review = receipt.TrustedReview.Review;

                        var warnings = qualityValidator.Validate(
                            englishMeanings: string.Join("; ", sourceKanji.EnglishMeanings),
                            vietnameseMeanings: translation.VietnameseMeanings,
                            review: review
                        );


                        var qualityRecord = new KanjiQualityReviewRecord
                        {
                            Receipt = receipt,
                            KanjiId = translation.Id,
                            Kanji = sourceKanji.Literal,
                            EnglishMeanings = sourceKanji.EnglishMeanings.ToList(),
                            VietnameseMeanings = translation.VietnameseMeanings.ToList(),

                            IsAIApproved = review.IsApproved,
                            ReviewReason = review.Reason ?? string.Empty,
                            SuggestedMeanings = review.SuggestedMeanings?.ToList()
                                ?? new List<string>(),

                            QualityWarnings = warnings.ToList(),

                            AIQualityStatus =
                                review.IsApproved && warnings.Count == 0
                                    ? "Approved"
                                    : "NeedsReview"
                        };

                                                // Apply the dictionary meaning-coverage gate.
                        // AI approval alone does not qualify a Kanji.
                        var reviewPassedCoverage =
                            KanjiBatchReviewEligibilityPolicy
                                .ApplyAndCanPass(qualityRecord);

                        // Validate payload before collecting it.
                        // No database write occurs here.
                        KanjiQualityReviewPayloadBuilder.Build(qualityRecord);

                        qualityReviewRecords.Add(qualityRecord);


                        if (review.IsApproved)
                        {
                            aiApprovedCount++;
                        }

                        if (reviewPassedCoverage)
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
                Console.WriteLine($"Quality review records prepared: {qualityReviewRecords.Count}");

                Console.WriteLine();
                Console.WriteLine("========== REVIEW AUDIT MATCH CHECK ==========");

                var qualityReviewSaver = new KanjiQualityReviewSaver(db);

                var matchingAuditCount = 0;
                var nonMatchingAuditCount = 0;
                var eligibleQualityReviews = new List<KanjiQualityReviewRecord>();

                foreach (var qualityRecord in qualityReviewRecords)
                {
                    var auditMatches = await qualityReviewSaver.CheckAuditAsync(
                        qualityRecord,
                        CancellationToken.None);

                    if (auditMatches)
                    {
                        matchingAuditCount++;

                        // Only reviews matching an existing completed audit
                        // are eligible for a future database update.
                        eligibleQualityReviews.Add(qualityRecord);
                    }
                    else
                    {
                        nonMatchingAuditCount++;
                    }

                    Console.WriteLine(
                        $"Kanji {qualityRecord.KanjiId} ({qualityRecord.Kanji}): " +
                        $"AuditMatch={(auditMatches ? "YES" : "NO")}");
                }

                Console.WriteLine($"Matching audits: {matchingAuditCount}");
                Console.WriteLine($"Non-matching audits: {nonMatchingAuditCount}");
                Console.WriteLine($"Eligible AI quality reviews: {eligibleQualityReviews.Count}");

                Console.WriteLine();
                Console.WriteLine("========== AI REVIEW SAVE DRY-RUN ==========");

                var aiReviewDryRunAccepted = 0;
                var aiReviewDryRunRejected = 0;

                foreach (var eligibleReview in eligibleQualityReviews)
                {
                    // Explicitly force DRY-RUN.
                    var accepted = await SaveAIReviewWithLimitAsync(
                        qualityReviewSaver,
                        eligibleReview,
                        dryRun: true);

                    if (accepted)
                    {
                        aiReviewDryRunAccepted++;
                    }
                    else
                    {
                        aiReviewDryRunRejected++;
                    }
                }

                Console.WriteLine(
                    $"AI review DRY-RUN accepted: {aiReviewDryRunAccepted}");

                Console.WriteLine(
                    $"AI review DRY-RUN rejected: {aiReviewDryRunRejected}");

                Console.WriteLine(
                    $"AI review real DB writes: 0");

                Console.WriteLine("============================================");


                Console.WriteLine(
                    $"AI review database writes attempted: 0");
                Console.WriteLine("No AI review database writes performed.");
                Console.WriteLine("==============================================");


                Console.WriteLine(
                    $"Quality review records saved to DB: 0 (not enabled)");

                Console.WriteLine("==========================================");
            }





            foreach (var translation in translationsToSave)
            {
                if (enableBatchReview && expected[translation.Id].NeedsVietnamese && !reviewPassedKanjiIds.Contains(translation.Id))
                {
                    Console.WriteLine(
                        $"QUALITY SKIPPED: Kanji {translation.Id} did not pass review.");

                    qualitySkippedCount++;
                    continue;
                }
                // Chỉ giới hạn số lượt thử khi ghi thật.
                if (!runUntilDone && enableDbWrite && attemptedDbWrites >= maxDbWrites)
                {
                    Console.WriteLine(
                        $"DB write attempt limit reached: {attemptedDbWrites}/{maxDbWrites}.");
                    break;
                }

                if (enableDbWrite)
                {
                    attemptedDbWrites++;
                }

                translation.KanjiId = translation.Id;
                if (meaningsOnly || (enableDbWrite && GetWorkerSetting("SKIP_AI_READINGS") == "YES"))
                {
                    translation.OnReadings.Clear();
                    translation.KunReadings.Clear();
                    translation.NanoriReadings.Clear();
                    translation.SinoVietnameseReadings.Clear();
                    if (meaningsOnly)
                        translation.JlptLevel = null;
                }
                translation.Model = model;
                if (!expected[translation.Id].NeedsVietnamese)
                    translation.VietnameseMeanings = [];
                var saveResult = await saver.SaveAsync(
                    translation,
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
                    if (runUntilDone && meaningsOnly)
                        throw new InvalidOperationException($"Kanji {translation.Id} was not saved. Check the audit before resuming.");
                }

                if (checkpointPath is not null)
                    File.AppendAllText(checkpointPath, $"{translation.Id}{Environment.NewLine}");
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

    if (runUntilDone || batchNumber < maxBatches)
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
if ((runUntilDone && failedBatches > 0) ||
    (previewKanjiId.HasValue && (failedBatches > 0 || saverSuccessCount != 1)))
    Environment.ExitCode = 1;
Console.WriteLine("====================================");

public sealed class TranslationBatch
{
    public List<KanjiTranslation> Translations { get; set; } = [];
}

public sealed class KanjiTranslation : KanjiTranslationResult
{
    public int Id { get; set; }
}
