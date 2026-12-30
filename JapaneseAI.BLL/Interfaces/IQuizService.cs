using JapaneseAI.BLL.DTOs.Learning;

namespace JapaneseAI.BLL.Interfaces;
public interface IQuizService
{
    Task<QuizResult> ActiveQuiz(Guid owner, CancellationToken ct);
    Task<QuizSessionDto> GetQuiz(Guid owner, Guid id, CancellationToken ct);
    Task<QuizResult> StartQuiz(Guid owner, QuizInput input, CancellationToken ct);
    Task<QuizSessionDto> AnswerQuiz(Guid owner, Guid id, QuizAnswer input, CancellationToken ct);
}
