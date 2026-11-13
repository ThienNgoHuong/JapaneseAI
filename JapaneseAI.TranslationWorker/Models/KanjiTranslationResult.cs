
namespace JapaneseAI.TranslationWorker.Models;

public sealed class KanjiTranslationResult
{
    public int KanjiId { get; set; }

    public List<string> VietnameseMeanings { get; set; } = [];

    public string Provider { get; set; } = "Google";

    public string Model { get; set; } = string.Empty;
}
