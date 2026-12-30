using System.IO.Compression;
using System.Text;
using System.Text.Json;
using JapaneseAI.DAL.Context;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace JapaneseAI.TranslationWorker.Services;
internal static class KanjiUnihanPreviewCommand
{
    internal static async Task<int> RunAsync(string[] args)
    {
        if (args.Length != 3)
        {
            Console.Error.WriteLine("Use --preview-unihan <Unihan.zip> <new-report.json>.");
            return 2;
        }

        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("Configure ConnectionStrings__DefaultConnection.");
        var connection = new NpgsqlConnectionStringBuilder(connectionString)
        {
            Options = "-c default_transaction_read_only=on -c statement_timeout=30000"
        };
        var source = ReadArchive(args[1]);
        var options = new DbContextOptionsBuilder<JapaneseAIDbContext>().UseNpgsql(connection.ConnectionString).Options;
        await using var db = new JapaneseAIDbContext(options);
        await using var snapshot = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead);
        var missing = await db.Kanjis.AsNoTracking().Select(k => new { k.Id, k.Literal, MissingEnglish = !k.Meanings.Any(m => m.Language == "eng" && m.Meaning.Trim() != ""), MissingVietnamese = !k.Meanings.Any(m => m.Language == "vie" && m.Meaning.Trim() != ""), MissingSinoVietnamese = !k.Readings.Any(r => r.Type == "SinoVietnamese" && r.Reading.Trim() != "") }).Where(k => k.MissingEnglish || k.MissingSinoVietnamese).OrderBy(k => k.Id).ToListAsync();
        var candidates = missing.Where(k => source.ContainsKey(k.Literal)).Select(k =>
        {
            var entry = source[k.Literal];
            return new
            {
                k.Id,
                Kanji = k.Literal,
                k.MissingVietnamese,
                EnglishCandidate = k.MissingEnglish ? entry.Definition : null,
                VietnameseReadingCandidates = k.MissingSinoVietnamese ? entry.Vietnamese : [],
                RequiresReview = true
            };
        }).Where(k => k.EnglishCandidate is not null || k.VietnameseReadingCandidates.Length > 0).ToList();
        await using var output = new FileStream(args[2], FileMode.CreateNew, FileAccess.Write);
        await JsonSerializer.SerializeAsync(output, new
        {
            Source = "Unicode Unihan",
            Archive = Path.GetFileName(args[1]),
            ArchiveSha256 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(args[1]))),
            Database = connection.Database,
            GeneratedAtUtc = DateTime.UtcNow,
            DatabaseWritten = false,
            EnglishScope = "Definitions are primarily for modern written Chinese. Review Japanese usage before import.",
            ReadingScope = "Vietnamese pronunciations in Quốc ngữ. Review suitability as Sino-Vietnamese readings.",
            MissingEnglish = missing.Count(k => k.MissingEnglish),
            MissingSinoVietnamese = missing.Count(k => k.MissingSinoVietnamese),
            EnglishCandidates = candidates.Count(k => k.EnglishCandidate is not null),
            ReadingCandidates = candidates.Count(k => k.VietnameseReadingCandidates.Length > 0),
            Candidates = candidates
        }, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        Console.WriteLine($"Unihan candidates: {candidates.Count}; English: {candidates.Count(k => k.EnglishCandidate is not null)}; readings: {candidates.Count(k => k.VietnameseReadingCandidates.Length > 0)}.");
        Console.WriteLine("Database writes: 0. Report: " + Path.GetFullPath(args[2]));
        return 0;
    }

    private sealed record Entry(string? Definition, string[] Vietnamese);
    private static Dictionary<string, Entry> ReadArchive(string path)
    {
        var result = new Dictionary<string, Entry>(StringComparer.Ordinal);
        using var archive = ZipFile.OpenRead(path);
        foreach (var file in archive.Entries.Where(e => e.Name.EndsWith(".txt", StringComparison.Ordinal)))
        {
            using var reader = new StreamReader(file.Open(), Encoding.UTF8);
            while (reader.ReadLine() is { } line)
            {
                if (!line.StartsWith("U+", StringComparison.Ordinal))
                    continue;
                var columns = line.Split('\t', 3);
                if (columns.Length != 3 || columns[1] is not ("kDefinition" or "kVietnamese"))
                    continue;
                var literal = char.ConvertFromUtf32(Convert.ToInt32(columns[0][2..], 16));
                var entry = result.GetValueOrDefault(literal) ?? new Entry(null, []);
                result[literal] = columns[1] == "kDefinition" ? entry with
                {
                    Definition = columns[2]
                }

                : entry with
                {
                    Vietnamese = columns[2].Split(' ', StringSplitOptions.RemoveEmptyEntries)
                };
            }
        }

        return result;
    }
}
