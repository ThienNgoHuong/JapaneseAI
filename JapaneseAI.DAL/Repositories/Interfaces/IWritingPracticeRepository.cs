using JapaneseAI.DAL.Entities;

namespace JapaneseAI.DAL.Repositories.Interfaces;
public sealed record WritingTotals(int Attempts, int Characters, int Today, WritingAttempt? Latest);
public interface IWritingPracticeRepository
{
    Task<WritingAttempt?> FindAsync(Guid owner, Guid operation, CancellationToken ct);
    Task<bool> SymbolExistsAsync(string script, string symbol, CancellationToken ct);
    Task<WritingTotals> ProgressAsync(Guid owner, string? script, DateOnly today, CancellationToken ct);
    void Add(WritingAttempt attempt);
}
