namespace JapaneseAI.DAL.Entities;
public sealed class AiUsageEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid RequestId
    {
        get; set;
    }
    public Guid? JobId
    {
        get; set;
    }
    public Guid? OwnerId
    {
        get; set;
    }
    public int Attempt { get; set; } = 1;
    public string Feature { get; set; } = "Dokkai";
    public string Provider { get; set; } = "Gemini";
    public string Model { get; set; } = "";
    public string? ProviderRequestId
    {
        get; set;
    }
    public string Status { get; set; } = "Unknown";
    public string? ErrorCode
    {
        get; set;
    }
    public int? HttpStatus
    {
        get; set;
    }
    public long? InputTokens
    {
        get; set;
    }
    public long? OutputTokens
    {
        get; set;
    }
    public long? ThinkingTokens
    {
        get; set;
    }
    public long? CachedTokens
    {
        get; set;
    }
    public decimal? CostUsd
    {
        get; set;
    }
    public string CostSource { get; set; } = "Unknown";
    public DateTimeOffset CreatedAt
    {
        get; set;
    }
    public long DurationMs
    {
        get; set;
    }
}
