using JapaneseAI.BLL.DTOs.Learning;

namespace JapaneseAI.BLL.Interfaces;
public interface ISrsService
{
    Task<ReviewQueueDto> ReviewQueue(Guid owner, Guid? deck, CancellationToken ct);
    Task<SrsReviewDto> Grade(Guid owner, GradeInput input, CancellationToken ct);
    Task<List<ReviewStateDto>> ReviewStates(Guid owner, Guid? deck, CancellationToken ct);
    Task<SrsStateDto> ChangeState(Guid owner, Guid id, StateInput input, CancellationToken ct);
}
