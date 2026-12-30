using JapaneseAI.DAL.Entities;

namespace JapaneseAI.DAL.Repositories.Interfaces;
public interface INotebookRepository
{
    Task<(List<NotebookEntry> Items, int Total)> PageAsync(Guid owner, string? query, string? kind, string? status, int offset, CancellationToken ct);
    Task<NotebookEntry?> GetAsync(Guid owner, Guid id, CancellationToken ct);
    Task<NotebookEntry?> ByKeyAsync(Guid owner, string key, CancellationToken ct);
    Task<List<NotebookEntry>> LearningEntriesAsync(Guid owner, string kind, CancellationToken ct);
    void Add(NotebookEntry entry);
    void Remove(NotebookEntry entry);
}
