using JapaneseAI.DAL.Entities;

namespace JapaneseAI.DAL.Repositories.Interfaces;
public sealed record TranslationQueueSource(
    int EntityId,
    int DictionaryId,
    string Title,
    string Reading,
    int SenseOrder,
    List<string> English,
    List<string> Vietnamese);
public interface ITranslationQueueRepository
{
    Task<(List<AITranslationRecord> Items, int Total)> ListAsync(string type, long after, int limit, CancellationToken ct);
    Task<AITranslationRecord?> FindAsync(long id, CancellationToken ct);
    Task<List<TranslationQueueSource>> SourcesAsync(string type, int[] ids, CancellationToken ct);
}
