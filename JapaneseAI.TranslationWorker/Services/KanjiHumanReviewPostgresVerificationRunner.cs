
using JapaneseAI.DAL.Context;
using JapaneseAI.TranslationWorker.Models;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.TranslationWorker.Services;

public sealed class KanjiHumanReviewPostgresVerificationResult
{
    public int KanjiId { get; init; }
    public string Kanji { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public bool IsAccepted { get; init; }
    public bool DatabaseWritten { get; init; } = false;
    public List<string> Errors { get; init; } = new();
}

public static class KanjiHumanReviewPostgresVerificationRunner
{
    public static async Task<
        KanjiHumanReviewPostgresVerificationResult> VerifyAsync(
        JapaneseAIDbContext db,
        int kanjiId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(db);

        if (kanjiId <= 0)
        {
            return Reject(
                kanjiId,
                string.Empty,
                "Invalid KanjiId.");
        }

        // Read-only: obtain the current Kanji.
        var kanji = await db.Kanjis
            .AsNoTracking()
            .Where(x => x.Id == kanjiId)
            .Select(x => x.Literal)
            .SingleOrDefaultAsync(cancellationToken);

        if (kanji is null)
        {
            return Reject(
                kanjiId,
                string.Empty,
                "Kanji does not exist.");
        }

        // Read-only: obtain the persisted audit.
        var audit = await db.AITranslationRecords
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.EntityType == "Kanji" &&
                     x.EntityId == kanjiId &&
                     x.TargetLanguage == "vie",
                cancellationToken);

        if (audit is null)
        {
            return Reject(
                kanjiId,
                kanji,
                "Audit record is missing.");
        }

        // Fail closed: a persisted AI Review must exist.
        if (audit.AIQualityStatus != "Approved" &&
            audit.AIQualityStatus != "NeedsReview")
        {
            return Reject(
                kanjiId,
                kanji,
                "Audit has no persisted eligible AI review.");
        }

        if (string.IsNullOrWhiteSpace(audit.AIReviewJson) ||
            audit.AIReviewedAt is null ||
            string.IsNullOrWhiteSpace(audit.AIReviewSourceHash))
        {
            return Reject(
                kanjiId,
                kanji,
                "Persisted AI review evidence is incomplete.");
        }

        // This runner does not construct or approve a human
        // decision automatically.
        //
        // Future verification of an actual human decision
        // must use KanjiHumanReviewDatabaseWorkflow.

        return Reject(
            kanjiId,
            kanji,
            "Human review decision is required.");
    }

    private static KanjiHumanReviewPostgresVerificationResult Reject(
        int kanjiId,
        string kanji,
        string error)
    {
        return new KanjiHumanReviewPostgresVerificationResult
        {
            KanjiId = kanjiId,
            Kanji = kanji,
            Status = "DryRunRejected",
            IsAccepted = false,
            DatabaseWritten = false,
            Errors = new List<string> { error }
        };
    }
}
