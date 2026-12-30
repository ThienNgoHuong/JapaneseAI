namespace JapaneseAI.DAL.Entities;
public sealed class WritingAttempt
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
    public string Script { get; set; } = "";
    public string Symbol { get; set; } = "";
    public string Mode { get; set; } = "trace";
    public int DurationSeconds
    {
        get; set;
    }
    public int StrokeAttempts
    {
        get; set;
    }
    public int Hints
    {
        get; set;
    }
    public DateTimeOffset CompletedAt
    {
        get; set;
    }
    public DateOnly LocalDate
    {
        get; set;
    }
}
