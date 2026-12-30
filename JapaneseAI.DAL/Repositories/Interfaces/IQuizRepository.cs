using JapaneseAI.DAL.Entities;

namespace JapaneseAI.DAL.Repositories.Interfaces;
public interface IQuizRepository
{
    Task<QuizSession?> ActiveAsync(Guid owner, CancellationToken ct);
    Task<QuizSession?> GetAsync(Guid owner, Guid id, CancellationToken ct);
    void Add(QuizSession session);
}
