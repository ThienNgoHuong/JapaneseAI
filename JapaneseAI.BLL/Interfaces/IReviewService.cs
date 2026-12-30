using JapaneseAI.BLL.Translation.Models;

namespace JapaneseAI.BLL.Interfaces;
public enum ReviewOutcome
{
    Ok,
    Invalid,
    Missing,
    Conflict
}

public sealed record ReviewResponse(ReviewOutcome Outcome, object? Body = null);
public sealed record ReviewPreviewRequest(KanjiHumanReviewDecision? Decision, KanjiBatchReviewReportItem? ReportItem);
public sealed record ReviewSaveRequest(KanjiHumanReviewDecision? Decision, KanjiBatchReviewReportItem? ReportItem, string ReviewerName);
public sealed record ReviewListItemDto(int Id, string Literal, string AIQualityStatus);
public sealed record ReviewPageDto(IEnumerable<ReviewListItemDto> Items, int? NextAfterKanjiId);
public interface IReviewService
{
    bool CanSave
    {
        get;
    }

    Task<ReviewPageDto> ListAsync(int after, bool needsReview, CancellationToken token);
    Task<ReviewResponse> DetailAsync(int id, CancellationToken token);
    Task<ReviewResponse> PreviewAsync(int id, ReviewPreviewRequest request, CancellationToken token);
    Task<ReviewResponse> SaveAsync(int id, ReviewSaveRequest request, CancellationToken token);
    object Sample();
    ReviewResponse PreviewSample(KanjiHumanReviewDecision decision);
}
