namespace JapaneseAI.BLL.Translation.Models;
public sealed class KanjiQualityReviewRecord
{
    internal KanjiGeminiReviewReceipt? Receipt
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
}
