using System.Text.Json;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.BLL.Translation.Models;
using JapaneseAI.BLL.Translation.Services;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;

namespace JapaneseAI.BLL.Services;
public sealed class ReviewService : IReviewService
{
    private readonly IReviewRepository _repository;
    public ReviewService(IReviewRepository repository)
    {
        _repository = repository;
    }

    public bool CanSave => _repository.CanSave;

    public async Task<ReviewPageDto> ListAsync(int after, bool needsReview, CancellationToken token)
    {
        const int size = 25;
        var rows = await _repository.ListAsync(after, needsReview, size + 1, token);
        return new(rows.Take(size).Select(x => new ReviewListItemDto(x.Id, x.Literal, x.AIQualityStatus)).ToArray(), rows.Count > size ? (int?)rows[size - 1].Id : null);
    }

    public async Task<ReviewResponse> DetailAsync(int id, CancellationToken token)
    {
        var snapshot = await _repository.ReadAsync(id, token);
        var audit = snapshot.Audit;
        if (snapshot.Literal is null || audit is null || audit.Status != "Completed" || audit.ReviewStatus != "PendingReview" || audit.AIQualityStatus is not ("Approved" or "NeedsReview") || audit.AIReviewJson is null || audit.AIReviewedAt is null || audit.AIReviewSourceHash is null)
            return new(ReviewOutcome.Missing);
        JsonElement evidence;
        try
        {
            evidence = JsonSerializer.Deserialize<JsonElement>(audit.AIReviewJson);
            if (evidence.ValueKind != JsonValueKind.Object)
                return EvidenceError();
        }
        catch (JsonException)
        {
            return EvidenceError();
        }

        return new(ReviewOutcome.Ok, new
        {
            KanjiId = id,
            Literal = snapshot.Literal,
            EnglishMeanings = snapshot.English,
            VietnameseMeanings = snapshot.Vietnamese,
            audit.AIQualityStatus,
            audit.AIReviewedAt,
            SourceHash = audit.AIReviewSourceHash,
            Evidence = evidence,
            CanSave
        });
    }

    public async Task<ReviewResponse> PreviewAsync(int id, ReviewPreviewRequest request, CancellationToken token)
    {
        if (request.Decision is null || request.Decision.KanjiId != id || (request.ReportItem is not null && request.ReportItem.KanjiId != id))
            return new(ReviewOutcome.Invalid);
        var snapshot = await _repository.ReadAsync(id, token);
        var result = Evaluate(snapshot, request.Decision, request.ReportItem);
        return new(result.IsAccepted ? ReviewOutcome.Ok : ReviewOutcome.Conflict, result);
    }

    public async Task<ReviewResponse> SaveAsync(int id, ReviewSaveRequest request, CancellationToken token)
    {
        if (!CanSave)
            return new(ReviewOutcome.Missing);
        if (request.Decision is null || request.Decision.KanjiId != id || (request.ReportItem is not null && request.ReportItem.KanjiId != id))
            return new(ReviewOutcome.Invalid);
        var reviewer = request.ReviewerName?.Trim();
        if (string.IsNullOrWhiteSpace(reviewer) || reviewer.Length > 100)
            return new(ReviewOutcome.Conflict, Reject(request.Decision, ["Enter a reviewer name of at most 100 characters."]));
        var initial = request.ReportItem is null ? KanjiHumanReviewDecisionValidator.Validate(request.Decision) : KanjiHumanReviewSourceValidator.Validate(request.Decision, request.ReportItem);
        if (initial.Count > 0)
            return new(ReviewOutcome.Conflict, Reject(request.Decision, initial));
        var json = JsonSerializer.Serialize(new
        {
            ReviewerName = reviewer,
            RecordedAtUtc = DateTime.UtcNow,
            Decision = request.Decision
        });
        var result = await _repository.SaveTestAsync(id, request.Decision.Decision, json, snapshot =>
        {
            var preview = Evaluate(snapshot, request.Decision, request.ReportItem);
            return preview.IsAccepted ? new List<string>() : preview.Errors.Count > 0 ? preview.Errors : new List<string>
            {
                "Review was not accepted."
            };
        }, token);
        var response = result.Saved ? new KanjiHumanReviewWorkflowResult
        {
            KanjiId = id,
            Decision = request.Decision.Decision,
            Status = "Saved",
            IsAccepted = true,
            DatabaseWritten = true
        }

        : Reject(request.Decision, result.Errors);
        return new(result.Saved ? ReviewOutcome.Ok : ReviewOutcome.Conflict, response);
    }

    private static KanjiHumanReviewWorkflowResult Evaluate(
        ReviewSnapshot snapshot,
        KanjiHumanReviewDecision decision,
        KanjiBatchReviewReportItem? report)
    {
        var errors = KanjiHumanReviewDecisionValidator.Validate(decision);
        if (errors.Count > 0)
            return Reject(decision, errors);
        if (report is not null)
        {
            errors = KanjiHumanReviewSourceValidator.Validate(decision, report);
            if (errors.Count > 0)
                return Reject(decision, errors);
        }

        if (snapshot.Literal is null)
            return Reject(decision, ["Current Kanji does not exist."]);
        if (snapshot.Literal != decision.Kanji)
            return Reject(decision, ["Current Kanji literal differs from reviewed source."]);
        report ??= KanjiPersistedReviewReportReader.Read(snapshot.Audit);
        errors = KanjiAIReviewEvidenceValidator.Validate(snapshot.Audit, report);
        if (errors.Count > 0)
            return Reject(decision, errors);
        return KanjiHumanReviewWorkflow.Evaluate(decision, report, snapshot.Audit, snapshot.English, snapshot.Vietnamese);
    }

    private static ReviewResponse EvidenceError() =>
        new(ReviewOutcome.Conflict, new
        {
            Errors = new[] { "Persisted AI review evidence is invalid." }
        });
    private static KanjiHumanReviewWorkflowResult Reject(KanjiHumanReviewDecision? decision, IEnumerable<string> errors) => new()
    {
        KanjiId = decision?.KanjiId ?? 0,
        Decision = decision?.Decision ?? "",
        Status = "DryRunRejected",
        Errors = errors.ToList()
    };
    public object Sample()
    {
        var (report, audit) = CreateSample();
        return new
        {
            report.KanjiId,
            Literal = report.Kanji,
            report.EnglishMeanings,
            report.VietnameseMeanings,
            report.SourceHash,
            Evidence = JsonSerializer.Deserialize<JsonElement>(audit.AIReviewJson!)
        };
    }

    public ReviewResponse PreviewSample(KanjiHumanReviewDecision decision)
    {
        var (report, audit) = CreateSample();
        var result = KanjiHumanReviewWorkflow.Evaluate(decision, report, audit, report.EnglishMeanings, report.VietnameseMeanings);
        return new(result.IsAccepted ? ReviewOutcome.Ok : ReviewOutcome.Conflict, result);
    }

    // Sample construction retained unchanged from the existing admin workflow.
    private static (KanjiBatchReviewReportItem Report, AITranslationRecord Audit) CreateSample()
    {
        var review = new KanjiQualityReviewRecord
        {
            KanjiId = 1,
            Kanji = "亜",
            EnglishMeanings = ["Asia"],
            VietnameseMeanings = ["châu Á"],
            AIQualityStatus = "Approved",
            IsAIApproved = true,
            ReviewReason = "Nhận xét mẫu để thử quy trình duyệt."
        };
        var payload = KanjiQualityReviewPayloadBuilder.Build(review);
        var report = new KanjiBatchReviewReportItem
        {
            KanjiId = review.KanjiId,
            Kanji = review.Kanji,
            EnglishMeanings = review.EnglishMeanings,
            VietnameseMeanings = review.VietnameseMeanings,
            IsAIApproved = review.IsAIApproved,
            AIQualityStatus = payload.Status,
            ReviewReason = review.ReviewReason,
            SourceHash = payload.SourceHash,
            AuditMatched = true,
            SaverDryRunAccepted = true,
            TransactionCheckPassed = true
        };
        var audit = new AITranslationRecord
        {
            EntityType = "Kanji",
            EntityId = review.KanjiId,
            TargetLanguage = "vie",
            Status = "Completed",
            AIQualityStatus = payload.Status,
            AIReviewJson = payload.ReviewJson,
            AIReviewedAt = payload.ReviewedAt,
            AIReviewSourceHash = payload.SourceHash,
            TranslationJson = JsonSerializer.Serialize(review.VietnameseMeanings)
        };
        return (report, audit);
    }
}
