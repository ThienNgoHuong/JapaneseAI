namespace JapaneseAI.DAL.Entities;
public sealed class LearningSettings
{
    public Guid OwnerId
    {
        get; set;
    }
    public int DailyGoal { get; set; } = 20;
    public int NewCardsPerDay { get; set; } = 20;
    public string TimeZone { get; set; } = "Asia/Ho_Chi_Minh";
    public Guid Version { get; set; } = Guid.Empty;
}

public sealed class NotebookEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerId
    {
        get; set;
    }
    public string Key { get; set; } = "";
    public string Kind { get; set; } = "manual";
    public string? SourceId
    {
        get; set;
    }
    public string Word { get; set; } = "";
    public string Reading { get; set; } = "";
    public string Vietnamese { get; set; } = "";
    public string English { get; set; } = "";
    public string Notes { get; set; } = "";
    public string Context { get; set; } = "";
    public string SourceLabel { get; set; } = "";
    public string Status { get; set; } = "Learning";
    public DateTimeOffset UpdatedAt
    {
        get; set;
    }
    public Guid Version { get; set; } = Guid.NewGuid();
}

public sealed class PersonalReading
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerId
    {
        get; set;
    }
    public int ArticleId
    {
        get; set;
    }
    public string Title { get; set; } = "";
    public string Source { get; set; } = "";
    public bool Bookmarked
    {
        get; set;
    }
    public string Status { get; set; } = "InProgress";
    public int? SectionId
    {
        get; set;
    }
    public int BlockIndex
    {
        get; set;
    }
    public double Offset
    {
        get; set;
    }
    public double Progress
    {
        get; set;
    }
    public double MaxProgress
    {
        get; set;
    }
    public string Revision { get; set; } = "";
    public int Cycle
    {
        get; set;
    }
    public DateTimeOffset UpdatedAt
    {
        get; set;
    }
    public Guid Version { get; set; } = Guid.NewGuid();
}

public sealed class SrsState
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerId
    {
        get; set;
    }
    public Guid CardId
    {
        get; set;
    }
    public string Stage { get; set; } = "New";
    public int IntervalDays
    {
        get; set;
    }
    public DateTimeOffset DueAt
    {
        get; set;
    }
    public bool Paused
    {
        get; set;
    }
    public Guid Version { get; set; } = Guid.NewGuid();
}

public sealed class SrsReview
{
    public Guid Id
    {
        get; set;
    }
    public Guid OwnerId
    {
        get; set;
    }
    public Guid CardId
    {
        get; set;
    }
    public string Front { get; set; } = "";
    public string Back { get; set; } = "";
    public string Grade { get; set; } = "";
    public DateTimeOffset ReviewedAt
    {
        get; set;
    }
    public DateOnly LocalDate
    {
        get; set;
    }
    public bool WasNew
    {
        get; set;
    }
    public string Stage { get; set; } = "";
    public int IntervalDays
    {
        get; set;
    }
    public DateTimeOffset DueAt
    {
        get; set;
    }
    public Guid ResultVersion
    {
        get; set;
    }
}

public sealed class QuizSession
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerId
    {
        get; set;
    }
    public string Subject { get; set; } = "vocabulary";
    public string Mode { get; set; } = "meaning";
    public int Level { get; set; } = 5;
    public string Source { get; set; } = "dictionary";
    public string Language { get; set; } = "vi";
    public string Status { get; set; } = "Active";
    public string QuestionsJson { get; set; } = "[]";
    public DateTimeOffset CreatedAt
    {
        get; set;
    }
    public DateTimeOffset? CompletedAt
    {
        get; set;
    }
    public Guid Version { get; set; } = Guid.NewGuid();
}

public sealed class StudyActivity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerId
    {
        get; set;
    }
    public string Key { get; set; } = "";
    public string Kind { get; set; } = "";
    public string EntityId { get; set; } = "";
    public string Title { get; set; } = "";
    public DateTimeOffset OccurredAt
    {
        get; set;
    }
    public DateOnly LocalDate
    {
        get; set;
    }
}
