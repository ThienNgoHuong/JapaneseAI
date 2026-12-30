using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.GrammarImporter;
public sealed record SourceExample(
    [property: JsonPropertyName("jp")] string Japanese,
    [property: JsonPropertyName("romaji")] string? Romaji,
    [property: JsonPropertyName("en")] string English);
public sealed record SourceGrammar(
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("short_explanation")] string ShortExplanation,
    [property: JsonPropertyName("long_explanation")] string LongExplanation,
    [property: JsonPropertyName("formation")] string Formation,
    [property: JsonPropertyName("examples")] SourceExample[] Examples);
public sealed record GrammarSourceFile(int Level, string File, string Hash, SourceGrammar[] Records);
public sealed record GrammarSnapshot(string Revision, GrammarSourceFile[] Files)
{
    public int PointCount => Files.Sum(f => f.Records.Length);
    public int ExampleCount => Files.Sum(f => f.Records.Sum(r => r.Examples.Length));
}

public sealed record GrammarImportResult(int Inserted, int Skipped, int Examples);
public static class GrammarImportService
{
    public static async Task<GrammarSnapshot> ReadAsync(string directory, CancellationToken token = default)
    {
        var files = new List<GrammarSourceFile>();
        foreach (var level in new[]
        {
            5,
            4,
            3,
            2,
            1
        }

        )
        {
            var name = $"grammar_ja_N{level}_full_alphabetical_0001.json";
            var path = Path.Combine(directory, name);
            var bytes = await File.ReadAllBytesAsync(path, token);
            var text = await File.ReadAllTextAsync(path, Encoding.UTF8, token);
            var records = JsonSerializer.Deserialize<SourceGrammar[]>(text) ?? throw new InvalidDataException($"Empty source: {name}");
            if (records.Length == 0)
                throw new InvalidDataException($"Empty grammar level: {name}");
            foreach (var record in records)
            {
                if (string.IsNullOrWhiteSpace(record.Title) || record.Title.Length > 500 || string.IsNullOrWhiteSpace(record.ShortExplanation) || string.IsNullOrWhiteSpace(record.LongExplanation) || string.IsNullOrWhiteSpace(record.Formation) || record.Examples is null || record.Examples.Length == 0 || record.Examples.Any(e => string.IsNullOrWhiteSpace(e.Japanese) || string.IsNullOrWhiteSpace(e.English)))
                    throw new InvalidDataException($"Invalid grammar record in {name}.");
            }

            files.Add(new(level, name, Convert.ToHexString(SHA256.HashData(bytes)), records));
        }

        var fingerprint = string.Join('\n', files.Select(f => f.File + ":" + f.Hash));
        return new(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(fingerprint))), files.ToArray());
    }

    public static async Task<GrammarImportResult> ImportAsync(JapaneseAIDbContext db, GrammarSnapshot snapshot, CancellationToken token = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, token);
        var existing = await db.GrammarPoints.Where(g => g.SourceName == "Hanabira").ToDictionaryAsync(g => g.SourceKey, token);
        if (existing.Values.Any(g => g.SourceRevision != snapshot.Revision))
            throw new InvalidOperationException("Source revision differs. Review the source diff before replacing imported content.");
        var inserted = 0;
        var skipped = 0;
        var examples = 0;
        var audit = new GrammarImportRun
        {
            SourceRevision = snapshot.Revision,
            ManifestJson = JsonSerializer.Serialize(snapshot.Files.Select(f => new { f.Level, f.File, f.Hash, Count = f.Records.Length }))
        };
        db.GrammarImportRuns.Add(audit);
        foreach (var file in snapshot.Files)
        {
            for (var index = 0; index < file.Records.Length; index++)
            {
                var key = $"Hanabira:{file.File}:{index}";
                if (existing.ContainsKey(key))
                {
                    skipped++;
                    continue;
                }

                var source = file.Records[index];
                var point = new GrammarPoint
                {
                    Title = source.Title,
                    JlptLevel = file.Level,
                    ShortExplanation = source.ShortExplanation,
                    LongExplanation = source.LongExplanation,
                    Formation = source.Formation,
                    SortOrder = index,
                    Language = "eng",
                    SourceName = "Hanabira",
                    SourceKey = key,
                    SourceRevision = snapshot.Revision,
                    SourceUrl = "https://github.com/tristcoil/hanabira.org-japanese-content/tree/main/grammar_json",
                    Examples = source.Examples.Select((e, i) => new GrammarExample { Japanese = e.Japanese, Romaji = e.Romaji ?? "", EnglishTranslation = e.English, SortOrder = i }).ToList()
                };
                db.GrammarPoints.Add(point);
                inserted++;
                examples += point.Examples.Count;
            }
        }

        audit.InsertedPoints = inserted;
        audit.SkippedPoints = skipped;
        audit.ExampleCount = examples;
        audit.Status = "Completed";
        audit.CompletedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return new(inserted, skipped, examples);
    }
}
