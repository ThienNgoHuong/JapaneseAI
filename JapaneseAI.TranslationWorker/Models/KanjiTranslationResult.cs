namespace JapaneseAI.TranslationWorker.Models;
public class KanjiTranslationResult
{
    public int KanjiId
    {
        get; set;
    }
    public List<string> VietnameseMeanings { get; set; } = [];
    public List<string> OnReadings { get; set; } = [];
    public List<string> KunReadings { get; set; } = [];
    public List<string> NanoriReadings { get; set; } = [];
    public List<string> SinoVietnameseReadings { get; set; } = [];
    public int? JlptLevel
    {
        get; set;
    }

    internal IEnumerable<(string Type, List<string> Values)> ReadingGroups()
    {
        yield return ("On", OnReadings);
        yield return ("Kun", KunReadings);
        yield return ("Nanori", NanoriReadings);
        yield return ("SinoVietnamese", SinoVietnameseReadings);
    }

    public string Provider { get; set; } = "Google";
    public string Model { get; set; } = string.Empty;
}
