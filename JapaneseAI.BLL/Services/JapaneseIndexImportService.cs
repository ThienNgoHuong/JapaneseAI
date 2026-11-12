using System.Text;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;

namespace JapaneseAI.BLL.Services;

public class JapaneseIndexImportService : IJapaneseIndexImportService
{
    private readonly IExampleSentenceIndexImportRepository _repository;

    public JapaneseIndexImportService(IExampleSentenceIndexImportRepository repository)
    {
        _repository = repository;
    }

    public async Task ImportAsync(string filePath, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(filePath))
            throw new FileNotFoundException(
                "Không tìm thấy jpn_indices.csv", filePath);

        Console.WriteLine("Loading existing sentence IDs...");

        var sentenceIds =
            await _repository.GetSentenceIdsAsync(cancellationToken);

        var indexedIds =
            await _repository.GetIndexedSentenceIdsAsync(cancellationToken);

        Console.WriteLine(
            $"Japanese-Vietnamese sentences: {sentenceIds.Count}");

        var batch = new List<ExampleSentenceIndex>();
        var processedSentenceIds = new HashSet<int>(indexedIds);

        var importedSentences = 0;
        var importedTokens = 0;

        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, bufferSize: 65536, useAsync: true);

        using var reader = new StreamReader( stream, Encoding.UTF8);

        string? line;

        while ((line = await reader.ReadLineAsync(cancellationToken)) != null)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var columns = line.Split('\t', 3);

            if (columns.Length < 3)
                continue;

            if (!int.TryParse(columns[0], out var tatoebaId))
                continue;

            if (!sentenceIds.TryGetValue(tatoebaId, out var exampleSentenceId))
                continue;

            if (!processedSentenceIds.Add(exampleSentenceId))
                continue;

            var tokens = JapaneseIndexParser.Parse(columns[2]);

            if (tokens.Count == 0)
                continue;

            foreach (var token in tokens)
            {
                batch.Add(new ExampleSentenceIndex
                {
                    ExampleSentenceId = exampleSentenceId,
                    BaseForm = token.BaseForm,
                    Reading = token.Reading,
                    SurfaceForm = token.SurfaceForm,
                    SenseNumber = token.SenseNumber,
                    RawToken = token.RawToken
                });
            }

            importedSentences++;
            importedTokens += tokens.Count;

            if (batch.Count >= 500)
            {
                await _repository.SaveBatchAsync(batch, cancellationToken);

                batch.Clear();

                Console.WriteLine(
                    $"Imported {importedSentences} sentences, " +
                    $"{importedTokens} tokens");
            }
        }

        if (batch.Count > 0)
        {
            await _repository.SaveBatchAsync(
                batch,
                cancellationToken);
        }

        Console.WriteLine("Japanese indices import completed.");

        Console.WriteLine(
            $"Imported sentences: {importedSentences}");

        Console.WriteLine(
            $"Imported tokens: {importedTokens}");
    }
}