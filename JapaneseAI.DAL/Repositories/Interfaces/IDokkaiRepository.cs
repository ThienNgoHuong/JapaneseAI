using JapaneseAI.DAL.Entities;

namespace JapaneseAI.DAL.Repositories.Interfaces;
public interface IDokkaiRepository
{
    Task<T> Locked<T>(Func<Task<T>> action, CancellationToken ct);
    Task<DokkaiSettings> Settings(CancellationToken ct);
    Task<DokkaiSettings?> SettingsReadOnly(CancellationToken ct);
    Task<List<DokkaiJob>> Jobs(Guid? owner, CancellationToken ct);
    Task<List<DokkaiArticle>> Articles(Guid? owner, CancellationToken ct);
    Task<List<DokkaiArticle>> ArticlesByIds(IEnumerable<Guid> ids, CancellationToken ct);
    Task<List<DokkaiAttempt>> Attempts(Guid owner, CancellationToken ct);
    Task<DokkaiArticle?> Article(Guid id, CancellationToken ct);
    Task<DokkaiAttempt?> Attempt(Guid owner, Guid id, CancellationToken ct);
    Task<List<DokkaiReport>> Reports(CancellationToken ct);
    Task<List<DokkaiUsage>> Usage(CancellationToken ct);
    Task<string[]> References(int level, string topic, CancellationToken ct);
    void Add<T>(T entity)
        where T : class;
    Task<bool> LeaseActive(Guid id, Guid token, CancellationToken ct);
    Task Save(CancellationToken ct);
}
