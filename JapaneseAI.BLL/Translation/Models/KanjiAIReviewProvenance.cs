namespace JapaneseAI.BLL.Translation.Models;
public sealed class KanjiAIReviewProvenance
{
    public string SourceType { get; set; } = "Unknown";
    public string Provider { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public string ExecutionId { get; set; } = string.Empty;
    public DateTime ExecutedAtUtc
    {
        get; set;
    }
    public bool IsSimulation { get; set; } = true;
    public string ReviewResultHash { get; set; } = string.Empty;
}
