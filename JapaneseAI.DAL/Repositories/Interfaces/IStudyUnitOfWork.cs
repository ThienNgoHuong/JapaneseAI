namespace JapaneseAI.DAL.Repositories.Interfaces;
public interface IStudyUnitOfWork
{
    Task<T> ExecuteAsync<T>(Guid owner, Func<Task<T>> operation, CancellationToken ct);
}

public sealed class StudyStorageConflictException : Exception;
