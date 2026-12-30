namespace JapaneseAI.DAL.Entities;
public class DokkaiSettings
{
    public int Id { get; set; } = 1;
    public bool Enabled { get; set; } = true;
    public bool Paused
    {
        get; set;
    }
    public string Model { get; set; } = "gemini-3.5-flash-lite";
    public int DailyLimit { get; set; } = 3;
    public int Concurrency { get; set; } = 1;
    public int RequestsPerMinute { get; set; } = 2;
    public int Capacity { get; set; } = 100;
    public int TimeoutSeconds { get; set; } = 120;
    public int Retries { get; set; } = 1;
    public int LifetimeMinutes { get; set; } = 15;
    public Guid Version { get; set; } = Guid.NewGuid();
}

public class DokkaiJob
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerId
    {
        get; set;
    }
    public Guid OperationId
    {
        get; set;
    }
    public int Level
    {
        get; set;
    }
    public string Kind { get; set; } = "short";
    public string Topic { get; set; } = "Daily life";
    public string Status { get; set; } = "Queued";
    public bool Exempt
    {
        get; set;
    }
    public DateOnly QuotaDate
    {
        get; set;
    }
    public DateTimeOffset CreatedAt
    {
        get; set;
    }
    public DateTimeOffset ExpiresAt
    {
        get; set;
    }
    public DateTimeOffset NextAt
    {
        get; set;
    }
    public DateTimeOffset? LastStartedAt
    {
        get; set;
    }
    public DateTimeOffset? LeaseUntil
    {
        get; set;
    }
    public Guid? LeaseToken
    {
        get; set;
    }
    public int Calls
    {
        get; set;
    }
    public string Model { get; set; } = "";
    public string Error { get; set; } = "";
    public Guid? ArticleId
    {
        get; set;
    }
}

public class DokkaiArticle
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerId
    {
        get; set;
    }
    public int Level
    {
        get; set;
    }
    public string Kind { get; set; } = "";
    public string Topic { get; set; } = "";
    public string Title { get; set; } = "";
    public string ContentJson { get; set; } = "{}";
    public bool Hidden
    {
        get; set;
    }
    public string Model { get; set; } = "";
    public string PromptVersion { get; set; } = "dokkai-v2";
    public DateTimeOffset CreatedAt
    {
        get; set;
    }
}

public class DokkaiAttempt
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerId
    {
        get; set;
    }
    public Guid ArticleId
    {
        get; set;
    }
    public string AnswersJson { get; set; } = "[]";
    public DateTimeOffset CreatedAt
    {
        get; set;
    }
    public DateTimeOffset? SubmittedAt
    {
        get; set;
    }
    public int Score
    {
        get; set;
    }
    public Guid Version { get; set; } = Guid.NewGuid();
}

public class DokkaiReport
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerId
    {
        get; set;
    }
    public Guid ArticleId
    {
        get; set;
    }
    public int? Question
    {
        get; set;
    }
    public string Reason { get; set; } = "";
    public string Description { get; set; } = "";
    public string Status { get; set; } = "Open";
    public DateTimeOffset CreatedAt
    {
        get; set;
    }
}

public class DokkaiUsage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid JobId
    {
        get; set;
    }
    public string Model { get; set; } = "";
    public string Status { get; set; } = "";
    public int? InputTokens
    {
        get; set;
    }
    public int? OutputTokens
    {
        get; set;
    }
    public int? ThinkingTokens
    {
        get; set;
    }
    public DateTimeOffset CreatedAt
    {
        get; set;
    }
    public long DurationMs
    {
        get; set;
    }
}

public class DokkaiSettingAudit
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerId
    {
        get; set;
    }
    public DateTimeOffset CreatedAt
    {
        get; set;
    }
    public string BeforeJson { get; set; } = "";
    public string AfterJson { get; set; } = "";
}
