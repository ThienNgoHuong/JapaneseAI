using System.Xml;
using System.Xml.Linq;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;

namespace JapaneseAI.BLL.Services;

public class JmdictImportService : IJmdictImportService
{
    private readonly IJmdictImportRepository _repository;
    private const int BatchSize = 500;

    public JmdictImportService(
        IJmdictImportRepository repository)
    {
        _repository = repository;
    }

    public async Task<int> ImportAsync(
        string filePath,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(filePath))
            throw new FileNotFoundException(
                "JMdict file not found.", filePath);

        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Parse,
            XmlResolver = null,
            MaxCharactersInDocument = 200_000_000,
            MaxCharactersFromEntities = 50_000_000
        };

        using var reader = XmlReader.Create(filePath, settings);

        var batch = new List<Vocabulary>();
        var imported = 0;

        while (reader.Read())
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (reader.NodeType != XmlNodeType.Element ||
                reader.LocalName != "entry")
                continue;

            var entry = (XElement)XNode.ReadFrom(reader);

            var vocabulary = ParseEntry(entry);

            if (vocabulary != null)
                batch.Add(vocabulary);

            if (batch.Count >= BatchSize)
            {
                imported += await _repository.SaveBatchAsync(
                    batch, cancellationToken);

                batch.Clear();
            }
        }

        if (batch.Count > 0)
        {
            imported += await _repository.SaveBatchAsync(
                batch, cancellationToken);
        }

        return imported;
    }

    private static Vocabulary? ParseEntry(XElement entry)
    {
        var entryIdText = (string?)entry.Element("ent_seq");

        if (!int.TryParse(entryIdText, out var entryId))
            return null;

        var kanjiForms = entry.Elements("k_ele")
            .Select(x => (string?)x.Element("keb"))
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x!)
            .ToList();

        var readings = entry.Elements("r_ele")
            .Select(x => (string?)x.Element("reb"))
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x!)
            .ToList();

        if (readings.Count == 0)
            return null;

        var senses = entry.Elements("sense").ToList();

        var vocabulary = new Vocabulary
        {
            JmdictEntryId = entryId,
            Word = kanjiForms.FirstOrDefault()
                ?? readings[0],
            Reading = readings[0],
            Meaning = string.Empty,
            JlptLevel = null
        };

        for (int i = 0; i < kanjiForms.Count; i++)
        {
            vocabulary.KanjiForms.Add(new VocabularyKanjiForm
            {
                Text = kanjiForms[i],
                SortOrder = i
            });
        }

        for (int i = 0; i < readings.Count; i++)
        {
            vocabulary.Readings.Add(new VocabularyReading
            {
                Reading = readings[i],
                IsPrimary = i == 0,
                SortOrder = i
            });
        }

        for (int i = 0; i < senses.Count; i++)
        {
            var glosses = senses[i].Elements("gloss")
                .Where(x =>
                {
                    var lang = (string?)x.Attribute(
                        XNamespace.Xml + "lang");

                    return lang == null || lang == "eng";
                })
                .Select(x => x.Value.Trim())
                .Where(x => x.Length > 0)
                .ToList();

            if (glosses.Count == 0)
                continue;

            var sense = new VocabularySense
            {
                Order = i,
                Language = "eng",
                Meaning = glosses[0][..Math.Min(
                    glosses[0].Length, 1000)]
            };

            for (int j = 0; j < glosses.Count; j++)
            {
                sense.Glosses.Add(new VocabularyGloss
                {
                    Language = "eng",
                    Meaning = glosses[j],
                    SortOrder = j
                });
            }

            vocabulary.Senses.Add(sense);
        }

        var firstMeaning = vocabulary.Senses
            .SelectMany(x => x.Glosses)
            .Select(x => x.Meaning)
            .FirstOrDefault();

        if (firstMeaning == null)
            return null;

        vocabulary.Meaning = firstMeaning[..Math.Min(
            firstMeaning.Length, 1000)];

        return vocabulary;
    }
}