using System.Text.Json;
using JapaneseAI.DAL.Repositories;

namespace JapaneseAI.BLL.Services;
public static class VocabularyJlptPolicy
{
    public static VocabularyJlptReceipt[] Parse(string text, IReadOnlyList<VocabularyJlptSource> sources)
    {
        using var doc = JsonDocument.Parse(text);
        var expected = sources.ToDictionary(x => x.Id);
        var seen = new HashSet<int>();
        var output = new List<VocabularyJlptReceipt>();
        foreach (var item in doc.RootElement.GetProperty("results").EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Array || item.GetArrayLength() != 2 || item[0].ValueKind != JsonValueKind.Number || item[1].ValueKind != JsonValueKind.Number || !item[0].TryGetInt32(out var id) || !item[1].TryGetInt32(out var level) || level is < 1 or > 5 || !expected.TryGetValue(id, out var source) || !seen.Add(id))
                throw new InvalidDataException("Unexpected, duplicate or invalid JLPT result.");
            output.Add(new(source, level, source.Hash()));
        }

        if (seen.Count != expected.Count)
            throw new InvalidDataException("Incomplete JLPT response.");
        return output.ToArray();
    }
}
