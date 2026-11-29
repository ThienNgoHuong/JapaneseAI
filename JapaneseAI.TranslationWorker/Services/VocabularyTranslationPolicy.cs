using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using JapaneseAI.DAL.Entities;

namespace JapaneseAI.TranslationWorker.Services;

public sealed record VocabularyTranslationSource(int SenseId, int VocabularyId, string Word,
    string Reading, string[] EnglishMeanings);
public sealed record VocabularyTranslationEntry(VocabularyTranslationSource Source,
    string SourceHash, string[] VietnameseMeanings, string Model);

public static class VocabularyTranslationPolicy
{
    public static VocabularyTranslationSource? Source(VocabularySense sense)
    {
        if (sense.Glosses.Any(g => g.Language == "vie" && !string.IsNullOrWhiteSpace(g.Meaning)))
            return null;
        var english = sense.Glosses.Where(g => g.Language == "eng")
            .OrderBy(g => g.SortOrder).ThenBy(g => g.Id).Select(g => g.Meaning.Trim())
            .Where(m => m.Length > 0).ToArray();
        if (english.Length == 0 && sense.Language == "eng" && !string.IsNullOrWhiteSpace(sense.Meaning))
            english = [sense.Meaning.Trim()];
        return !english.Any(m => m.Any(char.IsLetter)) ? null : new(sense.Id, sense.VocabularyId,
            sense.Vocabulary.Word, sense.Vocabulary.Reading, english);
    }

    public static string Hash(VocabularyTranslationSource source) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(source))));

    public static string[] Validate(string[] meanings)
    {
        if (meanings is null || meanings.Length is < 1 or > 30 ||
            meanings.Any(m => string.IsNullOrWhiteSpace(m) || m.Length > 1000 ||
                m.Any(c => char.IsControl(c) || IsJapaneseScript(c)) ||
                m.Contains('\ufffd') || m.Contains("??", StringComparison.Ordinal) ||
                System.Text.RegularExpressions.Regex.IsMatch(m, @"\p{L}\?+\p{L}")))
            throw new InvalidDataException("Invalid Vietnamese meanings: expected 1–30 Vietnamese strings without Japanese script, max 1000 characters each.");
        return meanings.Select(m => m.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static bool IsJapaneseScript(char c) =>
        c is >= '\u3040' and <= '\u30ff' or >= '\u3400' and <= '\u9fff'
            or >= '\uf900' and <= '\ufaff' or >= '\uff66' and <= '\uff9f' || char.IsSurrogate(c);
}
