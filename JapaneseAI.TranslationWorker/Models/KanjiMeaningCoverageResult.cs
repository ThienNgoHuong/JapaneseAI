namespace JapaneseAI.TranslationWorker.Models;
public sealed class KanjiMeaningCoverageResult
{
    public int KanjiId
    {
        get; set;
    }
    public string Kanji { get; set; } = string.Empty;
    public bool NeedsReview
    {
        get; set;
    }
    public List<string> Warnings { get; set; } = new();
    public List<string> MissingMeaningCandidates { get; set; } = new();
}
