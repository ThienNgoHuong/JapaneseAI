namespace JapaneseAI.BLL.Translation.Models;
public sealed class KanjiBatchReviewReport
{
    public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;
    public bool DryRun { get; set; } = true;
    public List<KanjiBatchReviewReportItem> Items { get; set; } = new();
}

public sealed class KanjiBatchReviewReportItem
{
    internal bool FromPersistedEvidence
    {
        get; init;
    }
    public int KanjiId
    {
        get; set;
    }
    public string Kanji { get; set; } = string.Empty;
    public List<string> EnglishMeanings { get; set; } = new();
    public List<string> VietnameseMeanings { get; set; } = new();
    public string AIQualityStatus { get; set; } = "NotReviewed";
    public bool IsAIApproved
    {
        get; set;
    }
    public string ReviewReason { get; set; } = string.Empty;
    public List<string> SuggestedMeanings { get; set; } = new();
    public List<string> QualityWarnings { get; set; } = new();
    public string? ReviewError
    {
        get; set;
    }
    public string SourceHash { get; set; } = string.Empty;
    public bool AuditMatched
    {
        get; set;
    }
    public bool SaverDryRunAccepted
    {
        get; set;
    }
    public bool TransactionCheckPassed
    {
        get; set;
    }
}
