using System.Text.Json;
namespace JapaneseAI.DAL.Repositories;

public static class JmdictKanjiPriorities
{
    private static readonly Lazy<Dictionary<string, int[]>> Data = new(() =>
    {
        using var stream = typeof(JmdictKanjiPriorities).Assembly.GetManifestResourceStream("JapaneseAI.KanjiVocabularyPriority.json")
            ?? throw new InvalidDataException("Missing JMdict vocabulary priority index.");
        using var document = JsonDocument.Parse(stream);
        return document.RootElement.GetProperty("items").Deserialize<Dictionary<string, int[]>>()
            ?? throw new InvalidDataException("Invalid vocabulary priority index.");
    });
    public static IReadOnlyList<int> For(string literal) => Data.Value.GetValueOrDefault(literal, []);
}
