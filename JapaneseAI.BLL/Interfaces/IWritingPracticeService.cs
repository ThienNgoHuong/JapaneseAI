using JapaneseAI.BLL.DTOs.Learning;

namespace JapaneseAI.BLL.Interfaces;
public interface IWritingPracticeService
{
    Task<WritingAttemptDto> SaveAsync(Guid owner, WritingInput input, CancellationToken ct);
    Task<WritingProgressDto> ProgressAsync(Guid owner, string? script, CancellationToken ct);
}
