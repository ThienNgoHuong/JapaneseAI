namespace JapaneseAI.DAL.Entities;
public class AITranslationRecord
{
    public long Id
    {
        get; set;
    }
    public string EntityType { get; set; } = string.Empty;
    public int EntityId
    {
        get; set;
    }
    public string TargetLanguage { get; set; } = "vie";
    public string Provider { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public string Status { get; set; } = "Pending";
    public string ReviewStatus { get; set; } = "PendingReview";
    public string AIQualityStatus { get; set; } = "NotReviewed";
    public string? AIReviewJson
    {
        get; set;
    }
    public DateTime? AIReviewedAt
    {
        get; set;
    }
    public string? AIReviewSourceHash
    {
        get; set;
    }
    public string? TranslationJson
    {
        get; set;
    }
    public string? ErrorMessage
    {
        get; set;
    }
    public int AttemptCount
    {
        get; set;
    }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt
    {
        get; set;
    }
}
