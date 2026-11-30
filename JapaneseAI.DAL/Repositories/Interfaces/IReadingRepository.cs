using JapaneseAI.DAL.Entities;
namespace JapaneseAI.DAL.Repositories.Interfaces;

public interface IReadingRepository
{
    Task<List<(ReadingSource Source, int Count)>> SourcesAsync(CancellationToken token);
    Task<(List<ReadingArticle> Items, int Total)> SearchAsync(string source, string query, string length, int page, int pageSize, CancellationToken token);
    Task<ReadingArticle?> GetAsync(int id, CancellationToken token);
    Task<ReadingMedia?> MediaAsync(int id, CancellationToken token);
}
