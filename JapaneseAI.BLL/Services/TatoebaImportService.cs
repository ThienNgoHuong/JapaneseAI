using JapaneseAI.BLL.Interfaces;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;

namespace JapaneseAI.BLL.Services;

public class TatoebaImportService : ITatoebaImportService
{
    private readonly IExampleSentenceImportRepository _repository;

    private const int BatchSize = 500;

    public TatoebaImportService(IExampleSentenceImportRepository repository)
    {
        _repository = repository;
    }

    public async Task ImportAsync(string directoryPath, CancellationToken cancellationToken = default)
    {
        var japanesePath = Path.Combine(directoryPath, "jpn_sentences.tsv");

        var vietnamesePath = Path.Combine(directoryPath, "vie_sentences.tsv");

        var linksPath = Path.Combine( directoryPath, "links.csv");

        foreach (var path in new[]
        {
            japanesePath,
            vietnamesePath,
            linksPath
        })
        {
            if (!File.Exists(path))
                throw new FileNotFoundException($"Không tìm thấy file: {path}");
        }

        Console.WriteLine("Đang đọc câu tiếng Việt...");

        var vietnamese = await LoadSentencesAsync(vietnamesePath, cancellationToken);

        Console.WriteLine($"Đã đọc {vietnamese.Count:N0} câu tiếng Việt.");

        Console.WriteLine("Đang đọc câu tiếng Nhật...");

        var japanese = await LoadSentencesAsync(japanesePath, cancellationToken);

        Console.WriteLine($"Đã đọc {japanese.Count:N0} câu tiếng Nhật.");

        Console.WriteLine("Đang đọc liên kết bản dịch...");

        var translations = new Dictionary<int, HashSet<int>>();

        using (var reader = new StreamReader(linksPath))
        {
            string? line;

            while ((line = await reader.ReadLineAsync(cancellationToken)) != null)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var parts = line.Split('\t');

                if (parts.Length < 2 ||
                    !int.TryParse(parts[0], out var firstId) ||
                    !int.TryParse(parts[1], out var secondId))
                {
                    continue;
                }

                int japaneseId;
                int vietnameseId;

                if (japanese.ContainsKey(firstId) && vietnamese.ContainsKey(secondId))
                {
                    japaneseId = firstId;
                    vietnameseId = secondId;
                }
                else if (japanese.ContainsKey(secondId) && vietnamese.ContainsKey(firstId))
                {
                    japaneseId = secondId;
                    vietnameseId = firstId;
                }
                else
                {
                    continue;
                }

                if (!translations.TryGetValue(japaneseId, out var vietnameseIds))
                {
                    vietnameseIds = new HashSet<int>();
                    translations[japaneseId] = vietnameseIds;
                }

                vietnameseIds.Add(vietnameseId);
            }
        }

        Console.WriteLine($"Tìm thấy {translations.Count:N0} câu Nhật có bản dịch Việt.");

        var existingIds =await _repository.GetExistingTatoebaIdsAsync(cancellationToken);

        var batch = new List<ExampleSentence>();

        var imported = 0;

        foreach (var (japaneseId, vietnameseIds) in translations)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (existingIds.Contains(japaneseId))
                continue;

            var sentence = new ExampleSentence
            {
                TatoebaId = japaneseId,
                JapaneseText = japanese[japaneseId]
            };

            foreach (var vietnameseId in vietnameseIds)
            {
                sentence.Translations.Add(new ExampleTranslation
                    {
                        TatoebaId = vietnameseId,
                        Text = vietnamese[vietnameseId], Language = "vie"
                    });
            }

            batch.Add(sentence);

            if (batch.Count >= BatchSize)
            {
                await _repository.SaveBatchAsync(batch, cancellationToken);

                imported += batch.Count;

                Console.WriteLine(
                    $"Đã import {imported:N0} câu Nhật...");

                batch.Clear();
            }
        }

        if (batch.Count > 0)
        {
            await _repository.SaveBatchAsync(batch, cancellationToken);

            imported += batch.Count;
        }

        Console.WriteLine($"Hoàn tất! Đã import {imported:N0} câu Nhật.");
    }

    public async Task ImportEnglishAsync(string directoryPath, CancellationToken cancellationToken = default)
    {
        var englishPath = Path.Combine(directoryPath, "eng_sentences.tsv");
        var linksPath = Path.Combine(directoryPath, "eng-jpn_links.tsv");
        foreach (var path in new[] { englishPath, linksPath })
            if (!File.Exists(path)) throw new FileNotFoundException("Missing Tatoeba export", path);
        var japanese = await _repository.GetExistingTatoebaIdsAsync(cancellationToken);
        var links = new Dictionary<int, HashSet<int>>();
        using (var reader = new StreamReader(linksPath))
        {
            while (await reader.ReadLineAsync(cancellationToken) is { } line)
            {
                var parts = line.Split('\t');
                if (parts.Length != 2 || !int.TryParse(parts[0], out var englishId) ||
                    !int.TryParse(parts[1], out var japaneseId) || !japanese.Contains(japaneseId)) continue;
                if (!links.TryGetValue(japaneseId, out var set)) links[japaneseId] = set = new();
                set.Add(englishId);
            }
        }
        // The official eng-jpn pair file is directional: English ID, Japanese ID.
        var needed = links.Values.SelectMany(x => x).ToHashSet();
        var english = new Dictionary<int, string>();
        using (var reader = new StreamReader(englishPath))
        {
            while (await reader.ReadLineAsync(cancellationToken) is { } line)
            {
                var parts = line.Split('\t', 3);
                if (parts.Length == 3 && parts[1] == "eng" && int.TryParse(parts[0], out var id) &&
                    needed.Contains(id) && !string.IsNullOrWhiteSpace(parts[2])) english[id] = parts[2].Trim();
            }
        }
        var changed = 0; var processed = 0;
        foreach (var chunk in links.Chunk(BatchSize))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var batch = chunk.ToDictionary(x => x.Key,
                x => x.Value.Where(english.ContainsKey).ToDictionary(id => id, id => english[id]));
            changed += await _repository.UpsertEnglishAsync(batch, cancellationToken);
            processed += chunk.Length;
            Console.WriteLine($"TATOEBA English: sentences {processed:N0}/{links.Count:N0}; added/updated translations {changed:N0}");
        }
        Console.WriteLine($"TATOEBA English complete: {processed:N0} existing Japanese sentences; {changed:N0} added/updated translations.");
    }

    private static async Task<Dictionary<int, string>> LoadSentencesAsync(string filePath, CancellationToken cancellationToken)
    {
        var result = new Dictionary<int, string>();

        using var reader = new StreamReader(filePath);

        string? line;

        while ((line = await reader.ReadLineAsync(cancellationToken)) != null)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var parts = line.Split('\t', 3);

            if (parts.Length < 3 || !int.TryParse(parts[0], out var id))
            {
                continue;
            }

            result[id] = parts[2];
        }

        return result;
    }
}