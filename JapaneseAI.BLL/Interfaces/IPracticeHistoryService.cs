namespace JapaneseAI.BLL.Interfaces;
public record PracticeHistoryItem(
    Guid Id,
    string Kind,
    string Title,
    int Level,
    string Status,
    int Answered,
    int Total,
    int? Score,
    DateTimeOffset At);
public record PracticeHistoryPage(
    PracticeHistoryItem[] Items,
    int Total,
    int Page,
    int PageSize,
    int Completed,
    int InProgress,
    PracticeHistoryItem[] Continue);
public interface IPracticeHistoryService
{
    Task<PracticeHistoryPage> Get(Guid owner, string kind, string status, int page, int pageSize, CancellationToken ct);
}
