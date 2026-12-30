using JapaneseAI.DAL.Context;
using JapaneseAI.TranslationWorker.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace JapaneseAI.TranslationWorker.Services;
internal static class KanjiAIReviewTestCommand
{
    internal static async Task<int> RunAsync(string[] args, CancellationToken cancellationToken)
    {
        if (args.Length != 2 || !int.TryParse(args[1], out var kanjiId) || kanjiId <= 0 || Environment.GetEnvironmentVariable(KanjiQualityReviewSaver.TestWriteSwitch) != "YES")
        {
            Console.Error.WriteLine("Use --save-ai-review-test <kanji-id> with ENABLE_AI_REVIEW_TEST_WRITE=YES.");
            return 2;
        }

        var configuredConnection = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");
        if (string.IsNullOrWhiteSpace(configuredConnection) || new NpgsqlConnectionStringBuilder(configuredConnection).Database != KanjiQualityReviewSaver.TestDatabase)
        {
            Console.Error.WriteLine("Set ConnectionStrings__DefaultConnection to japanese_ai_test_db.");
            return 2;
        }

        var apiKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            Console.Error.WriteLine("GEMINI_API_KEY is required.");
            return 2;
        }

        var options = new DbContextOptionsBuilder<JapaneseAIDbContext>().UseNpgsql(configuredConnection).Options;
        await using var db = new JapaneseAIDbContext(options);
        var audit = await db.AITranslationRecords.AsNoTracking().SingleOrDefaultAsync(a => a.EntityId == kanjiId && a.EntityType == "Kanji" && a.TargetLanguage == "vie", cancellationToken);
        if (KanjiAIReviewAuditEligibilityPolicy.Validate(audit, kanjiId).Count != 0)
        {
            Console.Error.WriteLine("Audit is missing or no longer eligible for AI review.");
            return 1;
        }

        var literal = await db.Kanjis.AsNoTracking().Where(k => k.Id == kanjiId).Select(k => k.Literal).SingleOrDefaultAsync(cancellationToken);
        var (english, vietnamese) = await KanjiCurrentMeaningsReader.ReadAsync(db, kanjiId, cancellationToken);
        if (literal is null || english.Count == 0 || !KanjiTranslationContentComparer.Matches(audit!.TranslationJson, vietnamese))
        {
            Console.Error.WriteLine("Current meanings do not match the translation audit.");
            return 1;
        }

        using var client = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(120)
        };
        var reviewer = new KanjiTranslationReviewer(client, apiKey, Environment.GetEnvironmentVariable("GEMINI_MODEL") ?? "gemini-3.5-flash-lite", usage: WorkerAiUsage.Create(configuredConnection));
        var receipt = await reviewer.ReviewWithReceiptAsync(kanjiId, literal, english, vietnamese, cancellationToken);
        var outcome = receipt.TrustedReview.Review;
        var warnings = new KanjiTranslationQualityValidator().Validate(string.Join("; ", english), vietnamese, outcome);
        var approved = outcome.IsApproved && warnings.Count == 0;
        var record = new KanjiQualityReviewRecord
        {
            Receipt = receipt,
            KanjiId = kanjiId,
            Kanji = literal,
            EnglishMeanings = english,
            VietnameseMeanings = vietnamese,
            IsAIApproved = approved,
            AIQualityStatus = approved ? "Approved" : "NeedsReview",
            ReviewReason = outcome.Reason,
            SuggestedMeanings = outcome.SuggestedMeanings?.ToList() ?? [],
            QualityWarnings = warnings
        };
        KanjiReviewCoveragePolicy.Apply(record);
        if (!await new KanjiQualityReviewSaver(db).SaveTestReviewAsync(record, cancellationToken))
        {
            Console.Error.WriteLine("AI review was not saved. Verify the current audit before retrying.");
            return 1;
        }

        Console.WriteLine($"Saved AI review for Kanji {kanjiId} in japanese_ai_test_db.");
        return 0;
    }
}
