namespace JapaneseAI.TranslationWorker.Models;
public sealed class KanjiBatchReviewValidationResult
{
    public bool IsValid
    {
        get; set;
    }
    public int TotalItems
    {
        get; set;
    }
    public int ApprovedCount
    {
        get; set;
    }
    public int NeedsReviewCount
    {
        get; set;
    }
    public int ReviewErrorCount
    {
        get; set;
    }
    public int SkippedCount
    {
        get; set;
    }
    public List<string> Errors { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
}
