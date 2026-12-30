namespace JapaneseAI.BLL.DTOs.Learning;
public sealed record WritingInput(
    Guid OperationId,
    string Script,
    string Symbol,
    string Mode,
    int DurationSeconds,
    int StrokeAttempts,
    int Hints);
public sealed record WritingAttemptDto(
    Guid Id,
    string Script,
    string Symbol,
    string Mode,
    int DurationSeconds,
    int StrokeAttempts,
    int Hints,
    DateTimeOffset CompletedAt);
public sealed record WritingProgressDto(int Attempts, int Characters, int Today, WritingAttemptDto? Latest);
