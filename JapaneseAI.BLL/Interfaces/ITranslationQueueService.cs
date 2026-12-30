using JapaneseAI.BLL.DTOs.Accounts;

namespace JapaneseAI.BLL.Interfaces;
public interface ITranslationQueueService
{
    Task<TranslationQueuePage> ListAsync(string type, long after, int limit, CancellationToken ct);
    Task<TranslationQueueDetail> DetailAsync(long id, CancellationToken ct);
}
