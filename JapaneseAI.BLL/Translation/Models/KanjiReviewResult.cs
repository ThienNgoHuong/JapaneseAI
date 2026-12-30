namespace JapaneseAI.BLL.Translation.Models;
public sealed class KanjiReviewResult
{
    public int KanjiId
    {
        get; set;
    }
    public bool IsApproved
    {
        get; set;
    }
    public string Reason { get; set; } = string.Empty;
    public List<string> SuggestedMeanings { get; set; } = new();
}
