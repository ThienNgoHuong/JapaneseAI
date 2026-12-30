using System.Security.Cryptography;
using System.Text.Json;

namespace JapaneseAI.BLL.Services;
public sealed record HanabiraKanjiEntry(string Literal, int Level, int Order);
public sealed record HanabiraKanjiSnapshot(
    string SourceUrl,
    string UpstreamBasisUrl,
    string RetrievedAt,
    string SourceSha256,
    List<HanabiraKanjiEntry> Items);
public sealed class HanabiraKanjiCatalog
{
    public HanabiraKanjiSnapshot Snapshot
    {
        get;
    }
    public string Hash
    {
        get;
    }

    public static readonly IReadOnlyDictionary<int, int> ExpectedCounts = new Dictionary<int, int>
    {
        [5] = 79,
        [4] = 166,
        [3] = 367,
        [2] = 367,
        [1] = 1232
    };
    public HanabiraKanjiCatalog()
    {
        using var stream = typeof(HanabiraKanjiCatalog).Assembly.GetManifestResourceStream("JapaneseAI.HanabiraKanji.json") ?? throw new InvalidDataException("Missing pinned Hanabira Kanji snapshot.");
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        var bytes = buffer.ToArray();
        Hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
        Snapshot = JsonSerializer.Deserialize<HanabiraKanjiSnapshot>(bytes, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? throw new InvalidDataException("Invalid Hanabira Kanji snapshot.");
        Validate(Snapshot);
    }

    public static void Validate(HanabiraKanjiSnapshot snapshot)
    {
        if (snapshot.SourceUrl != "https://hanabira.org/kanji" || snapshot.SourceSha256.Length != 64)
            throw new InvalidDataException("Invalid snapshot provenance.");
        var rows = snapshot.Items;
        if (rows.Count != 2211 || rows.Select(x => x.Literal).Distinct().Count() != rows.Count)
            throw new InvalidDataException("Missing or duplicate Kanji assignments.");
        foreach (var row in rows)
        {
            var runes = row.Literal.EnumerateRunes().ToArray();
            if (runes.Length != 1 || !((runes[0].Value >= 0x3400 && runes[0].Value <= 0x9fff) || (runes[0].Value >= 0x20000 && runes[0].Value <= 0x323af)) || !ExpectedCounts.ContainsKey(row.Level))
                throw new InvalidDataException("Invalid Kanji or JLPT level.");
        }

        foreach (var (level, count) in ExpectedCounts)
        {
            var orders = rows.Where(x => x.Level == level).Select(x => x.Order).Order().ToArray();
            if (!orders.SequenceEqual(Enumerable.Range(1, count)))
                throw new InvalidDataException($"Unexpected N{level} count or order.");
        }
    }
}
