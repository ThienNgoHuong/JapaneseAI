using System.Text.Json.Serialization;
using JapaneseAI.BLL.DTOs.AiUsage;

namespace JapaneseAI.BLL.DTOs.Dokkai;
public record GenerateDokkai(Guid OperationId, int Level, string Kind, string Topic);
public record DokkaiQuestion(
    [property: JsonRequired] string Prompt,
    [property: JsonRequired] string[] Options,
    [property: JsonRequired] int Correct,
    string? ExplanationVi,
    string? ExplanationEn,
    [property: JsonRequired] string Evidence);
public record DokkaiContent(
    string? Title,
    [property: JsonRequired] string[] Passages,
    [property: JsonRequired] DokkaiQuestion[] Questions);
public record DokkaiAnswerView(
    string Prompt,
    string[] Options,
    int? Correct,
    string? ExplanationVi,
    string? ExplanationEn,
    string? Evidence);
public record DokkaiAttemptView(
    Guid Id,
    Guid ArticleId,
    string Title,
    string[] Passages,
    DokkaiAnswerView[] Questions,
    int?[] Answers,
    bool Submitted,
    int? Score,
    Guid Version);
public record DokkaiArticleView(
    Guid Id,
    int Level,
    string Kind,
    string Topic,
    string Title,
    bool Hidden,
    DateTimeOffset CreatedAt,
    string Status = "New",
    Guid? ActiveAttemptId = null,
    int Answered = 0,
    int Total = 0,
    int? LatestScore = null,
    int CompletedCount = 0,
    Guid? LatestAttemptId = null,
    int? CharacterCount = null,
    int? TargetLength = null);
public record DokkaiJobView(
    Guid Id,
    int Level,
    string Kind,
    string Topic,
    string Status,
    int Calls,
    string Error,
    Guid? ArticleId,
    DateTimeOffset CreatedAt);
public record DokkaiQuota(int Limit, int Used, int Reserved, DateTimeOffset ResetsAt, bool Exempt);
public record DokkaiAnswerInput(Guid Version, int?[] Answers, bool Submit);
public record DokkaiReportInput(int? Question, string Reason, string Description);
public record DokkaiReportView(
    Guid Id,
    Guid ArticleId,
    int? Question,
    string Reason,
    string Description,
    string Status,
    DateTimeOffset CreatedAt);
public record DokkaiConfig(
    bool Enabled,
    bool Paused,
    string Model,
    int DailyLimit,
    int Concurrency,
    int RequestsPerMinute,
    int Capacity,
    int TimeoutSeconds,
    int Retries,
    int LifetimeMinutes,
    Guid Version);
public record DokkaiUsageView(
    Guid JobId,
    string Model,
    string Status,
    int? InputTokens,
    int? OutputTokens,
    int? ThinkingTokens,
    long DurationMs,
    DateTimeOffset CreatedAt);
public record LlmDokkaiRequest(
    int Level,
    string Kind,
    string Topic,
    int Questions,
    int Length,
    string[] References,
    [property: JsonIgnore] string? ValidationFeedback = null);
public record LlmDokkaiResult(
    DokkaiContent Content,
    int? InputTokens,
    int? OutputTokens,
    int? ThinkingTokens,
    AiProviderUsage? Usage = null);
public record DokkaiPassageDraft(
    string? Title,
    [property: JsonRequired] string[] Passages);
public record DokkaiQuestionsDraft(
    [property: JsonRequired] DokkaiQuestion[] Questions);
public record LlmPassageResult(
    DokkaiPassageDraft Draft,
    int? InputTokens,
    int? OutputTokens,
    int? ThinkingTokens,
    AiProviderUsage? Usage = null);
public record LlmQuestionsResult(
    DokkaiQuestion[] Questions,
    int? InputTokens,
    int? OutputTokens,
    int? ThinkingTokens,
    AiProviderUsage? Usage = null);
public record LlmPassageRepairRequest(
    int Level,
    string Kind,
    string Topic,
    int TargetLength,
    string? Title,
    string[] Passages,
    string ValidationFeedback);
public record LlmQuestionsRequest(
    int Level,
    string Kind,
    string Topic,
    string Title,
    string[] Passages,
    int Questions,
    string? ValidationFeedback = null);
public sealed class DokkaiProviderException : Exception
{
    public AiProviderUsage? Usage
    {
        get; set;
    }
    public bool Retryable
    {
        get;
    }
    public int DelaySeconds
    {
        get;
    }

    public DokkaiProviderException(string message, bool retryable, int delaySeconds = 30) : base(message)
    {
        Retryable = retryable;
        DelaySeconds = delaySeconds;
    }
}
