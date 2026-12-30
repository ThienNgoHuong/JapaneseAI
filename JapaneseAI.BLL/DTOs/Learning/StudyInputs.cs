namespace JapaneseAI.BLL.DTOs.Learning;
public record NotebookInput(
    string Word,
    string Reading = "",
    string Vietnamese = "",
    string English = "",
    string Notes = "",
    string Context = "",
    string SourceLabel = "",
    string Kind = "manual",
    string? SourceId = null,
    string Status = "Learning",
    Guid? Version = null);
public record SettingsInput(int DailyGoal, int NewCardsPerDay, string TimeZone, Guid Version);
public record ReadingInput(
    bool? Bookmarked = null,
    string? Action = null,
    int? SectionId = null,
    int BlockIndex = 0,
    double Offset = 0,
    double Progress = 0,
    string Revision = "",
    Guid? Version = null);
public record GradeInput(Guid OperationId, Guid CardId, Guid CardVersion, Guid? StateVersion, string Grade);
public record StateInput(string Action, Guid? Version);
public record QuizInput(
    string Subject = "vocabulary",
    string Mode = "meaning",
    int Level = 5,
    string Source = "dictionary",
    string Language = "vi",
    int Count = 10,
    bool AbandonActive = false,
    Guid? ActiveId = null);
public record QuizAnswer(Guid OperationId, int Index, int Choice, Guid Version);
public sealed class QuizQuestion
{
    public string Prompt { get; set; } = "";
    public string Kind { get; set; } = "";
    public string SourceId { get; set; } = "";
    public string[] Options { get; set; } = [];
    public int Correct
    {
        get; set;
    }
    public int? Answer
    {
        get; set;
    }
    public Guid? OperationId
    {
        get; set;
    }
}
