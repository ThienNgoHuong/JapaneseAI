
using JapaneseAI.DAL.Context;
using JapaneseAI.TranslationWorker.Models;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.TranslationWorker.Services;

public static class KanjiHumanReviewDatabaseWorkflow
{
    public static async Task<KanjiHumanReviewWorkflowResult> EvaluateAsync(
        JapaneseAIDbContext db,
        KanjiHumanReviewDecision? decision,
        KanjiBatchReviewReportItem? reportItem,
        CancellationToken cancellationToken = default)
        => await EvaluateAsync(db, decision, reportItem, usePersistedEvidence: false, cancellationToken);

    public static Task<KanjiHumanReviewWorkflowResult> EvaluatePersistedAsync(
        JapaneseAIDbContext db, KanjiHumanReviewDecision? decision, CancellationToken cancellationToken = default)
        => EvaluateAsync(db, decision, null, usePersistedEvidence: true, cancellationToken);

    private static async Task<KanjiHumanReviewWorkflowResult> EvaluateAsync(
        JapaneseAIDbContext db, KanjiHumanReviewDecision? decision,
        KanjiBatchReviewReportItem? reportItem, bool usePersistedEvidence, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);

        // Fail closed before accessing the database.
        var decisionErrors =
            KanjiHumanReviewDecisionValidator.Validate(decision);

        if (decisionErrors.Count > 0)
            return Reject(decision, decisionErrors);

        if (!usePersistedEvidence)
        {
            var reportErrors = KanjiHumanReviewSourceValidator.Validate(decision, reportItem);
            if (reportErrors.Count > 0)
                return Reject(decision, reportErrors);
        }

        // Read the current Kanji identity.
        var currentKanji = await db.Kanjis
            .AsNoTracking()
            .Where(x => x.Id == decision!.KanjiId)
            .Select(x => x.Literal)
            .SingleOrDefaultAsync(cancellationToken);

        if (currentKanji is null)
        {
            return Reject(
                decision,
                "Current Kanji does not exist.");
        }

        if (!string.Equals(
                currentKanji,
                decision!.Kanji,
                StringComparison.Ordinal))
        {
            return Reject(
                decision,
                "Current Kanji literal differs from reviewed source.");
        }

        // Read the persisted translation audit.
        var audit = await db.AITranslationRecords
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.EntityType == "Kanji" &&
                     x.EntityId == decision.KanjiId &&
                     x.TargetLanguage == "vie",
                cancellationToken);

        if (audit is null)
        {
            return Reject(
                decision,
                "Audit record is missing.");
        }

        if (usePersistedEvidence)
        {
            reportItem = KanjiPersistedReviewReportReader.Read(audit);
            var evidenceErrors = KanjiAIReviewEvidenceValidator.Validate(audit, reportItem);
            if (evidenceErrors.Count > 0)
                return Reject(decision, evidenceErrors);
        }

        // Read the current English and Vietnamese meanings.
        var (english, vietnamese) =
            await KanjiCurrentMeaningsReader.ReadAsync(
                db,
                decision.KanjiId,
                cancellationToken);

        // Existing workflow performs the final validation.
        return KanjiHumanReviewWorkflow.Evaluate(
            decision,
            reportItem,
            audit,
            english,
            vietnamese);
    }

    private static KanjiHumanReviewWorkflowResult Reject(
        KanjiHumanReviewDecision? decision,
        string error)
    {
        return Reject(decision, new[] { error });
    }

    private static KanjiHumanReviewWorkflowResult Reject(
        KanjiHumanReviewDecision? decision,
        IEnumerable<string> errors)
    {
        return new KanjiHumanReviewWorkflowResult
        {
            KanjiId = decision?.KanjiId ?? 0,
            Decision = decision?.Decision ?? string.Empty,
            Status = "DryRunRejected",
            IsAccepted = false,
            DatabaseWritten = false,
            Errors = errors.ToList()
        };
    }
}
