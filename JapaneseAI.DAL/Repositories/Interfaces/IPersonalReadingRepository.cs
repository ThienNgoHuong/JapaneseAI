using JapaneseAI.DAL.Entities;

namespace JapaneseAI.DAL.Repositories.Interfaces;
public interface IPersonalReadingRepository
{
    Task<List<PersonalReading>> ListAsync(Guid owner, string? filter, CancellationToken ct);
    Task<PersonalReading?> GetAsync(Guid owner, int articleId, CancellationToken ct);
    Task<ReadingArticle?> ArticleAsync(int id, CancellationToken ct);
    void Add(PersonalReading reading);
}
