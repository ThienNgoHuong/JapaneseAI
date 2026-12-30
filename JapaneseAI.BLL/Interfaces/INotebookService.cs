using JapaneseAI.BLL.DTOs.Learning;

namespace JapaneseAI.BLL.Interfaces;
public interface INotebookService
{
    Task<NotebookPageDto> Notebook(Guid owner, string? q, string? kind, string? status, int offset, CancellationToken ct);
    Task<NotebookEntryDto> SaveNotebook(Guid owner, Guid? id, NotebookInput input, CancellationToken ct);
    Task<DeletedDto> DeleteNotebook(Guid owner, Guid id, Guid version, CancellationToken ct);
}
