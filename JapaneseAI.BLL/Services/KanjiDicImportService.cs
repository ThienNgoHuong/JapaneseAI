
using System.Xml;
using System.Xml.Linq;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;

namespace JapaneseAI.BLL.Services;

public class KanjiDicImportService : IKanjiDicImportService
{
    private const int BatchSize = 500;

    private readonly IKanjiImportRepository _repository;

    public KanjiDicImportService(IKanjiImportRepository repository)
    {
        _repository = repository;
    }

    public async Task<int> ImportAsync(string filePath, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(filePath))
            throw new FileNotFoundException("KANJIDIC2 not found.", filePath);

        var existingLiterals = await _repository.GetExistingLiteralsAsync(cancellationToken);

        var batch = new List<Kanji>(BatchSize);
        var importedCount = 0;

        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Parse,
            XmlResolver = null,
            IgnoreWhitespace = true,
            MaxCharactersFromEntities = 1_000_000,
            MaxCharactersInDocument = 50_000_000
        };

        using var reader = XmlReader.Create(filePath, settings);

        // Mỗi character là một chữ Kanji.
        // ReadToFollowing tránh bỏ qua entry khi ReadFrom
        // đã di chuyển XmlReader đến node tiếp theo.
        while (reader.ReadToFollowing("character"))
        {
            cancellationToken.ThrowIfCancellationRequested();

            using var subtree = reader.ReadSubtree();
            subtree.MoveToContent();

            var element = XElement.Load(subtree);
            var kanji = ParseCharacter(element);

            if (kanji == null)
                continue;

            if (!existingLiterals.Add(kanji.Literal))
                continue;

            batch.Add(kanji);

            if (batch.Count >= BatchSize)
            {
                await _repository.SaveBatchAsync(
                    batch,
                    cancellationToken);

                importedCount += batch.Count;
                batch.Clear();

                Console.WriteLine($"Imported {importedCount} Kanji...");
            }
        }

        if (batch.Count > 0)
        {
            await _repository.SaveBatchAsync(batch, cancellationToken);

            importedCount += batch.Count;
        }

        return importedCount;
    }

    private static Kanji? ParseCharacter(XElement element)
    {
        var literal = element.Element("literal")?.Value.Trim();

        if (string.IsNullOrWhiteSpace(literal))
            return null;

        var misc = element.Element("misc");

        var strokeCount = ParseInt(misc?.Element("stroke_count")?.Value) ?? 0;

        var kanji = new Kanji
        {
            Literal = literal,
            StrokeCount = strokeCount,
            Grade = ParseInt( misc?.Element("grade")?.Value),
            Frequency = ParseInt(misc?.Element("freq")?.Value),
            JlptLevel = ParseInt( misc?.Element("jlpt")?.Value)
        };

        var readingMeaning = element.Element("reading_meaning");

        var readingElements = readingMeaning?
            .Descendants("reading") ?? Enumerable.Empty<XElement>();

        foreach (var reading in readingElements)
        {
            var type = reading.Attribute("r_type")?.Value;

            if (type != "ja_on" && type != "ja_kun")
                continue;

            kanji.Readings.Add(new KanjiReading
            {
                Type = type == "ja_on" ? "On" : "Kun",
                Reading = reading.Value.Trim()
            });
        }

        // Nanori là cách đọc dùng trong tên riêng.
        var nanoriElements = readingMeaning?.Elements("nanori") ?? Enumerable.Empty<XElement>();

        foreach (var nanori in nanoriElements)
        {
            kanji.Readings.Add(new KanjiReading
            {
                Type = "Nanori",
                Reading = nanori.Value.Trim()
            });
        }

        var meaningElements = readingMeaning?.Descendants("meaning") ?? Enumerable.Empty<XElement>();

        foreach (var meaning in meaningElements)
        {
            var language = meaning.Attribute("m_lang")?.Value;

            // KANJIDIC2 dùng meaning không có m_lang
            // để biểu diễn nghĩa tiếng Anh.
            if (language != null && language != "en")
                continue;

            var text = meaning.Value.Trim();

            if (string.IsNullOrWhiteSpace(text))
                continue;

            kanji.Meanings.Add(new KanjiMeaning
            {
                Language = "eng",
                Meaning = text
            });
        }

        return kanji;
    }

    private static int? ParseInt(string? value)
    {
        return int.TryParse(value, out var result)? result: null;
    }
}
