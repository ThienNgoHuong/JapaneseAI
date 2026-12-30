using JapaneseAI.DAL.Entities;

namespace JapaneseAI.DAL.Repositories.Interfaces;
public interface IPracticeHistoryRepository
{
    Task<List<DokkaiAttempt>> Dokkai(Guid owner, CancellationToken ct);
    Task<List<DokkaiArticle>> Articles(Guid owner, CancellationToken ct);
    Task<List<QuizSession>> Quizzes(Guid owner, CancellationToken ct);
}
