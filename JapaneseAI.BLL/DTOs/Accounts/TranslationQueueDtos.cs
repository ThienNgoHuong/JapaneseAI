namespace JapaneseAI.BLL.DTOs.Accounts;
public sealed record TranslationQueueItem(
    long AuditId,
    string EntityType,
    int EntityId,
    int? DictionaryId,
    string Title,
    string Reading,
    int SenseOrder,
    string AIQualityStatus,
    string Model,
    DateTime? CompletedAt);
public sealed record TranslationQueuePage(IReadOnlyList<TranslationQueueItem> Items, int Total, long? NextAfter);
public sealed record TranslationQueueDetail(
    TranslationQueueItem Item,
    List<string> English,
    List<string> CurrentVietnamese,
    List<string> TranslatedVietnamese,
    bool TranslationReadable,
    bool HasQualityEvidence);
