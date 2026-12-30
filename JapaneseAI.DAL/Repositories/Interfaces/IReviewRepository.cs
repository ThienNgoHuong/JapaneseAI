using JapaneseAI.DAL.Entities;

namespace JapaneseAI.DAL.Repositories.Interfaces;
public sealed record ReviewSnapshot(string? Literal, AITranslationRecord? Audit, List<string> English, List<string> Vietnamese);
public sealed record ReviewQueueItem(int Id, string Literal, string AIQualityStatus);
public sealed record ReviewStoreResult(bool Saved, List<string> Errors);
public interface IReviewRepository
{
    bool CanSave
    {
        get;
    }

    Task<List<ReviewQueueItem>> ListAsync(int after, bool needsReview, int limit, CancellationToken token);
    Task<ReviewSnapshot> ReadAsync(int id, CancellationToken token);
    Task<ReviewStoreResult> SaveTestAsync(
        int id,
        string decision,
        string reviewJson,
        Func<ReviewSnapshot, IReadOnlyList<string>> validate,
        CancellationToken token);
}
