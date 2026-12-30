using System.Text.Json;
using JapaneseAI.BLL.DTOs.Accounts;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;

namespace JapaneseAI.BLL.Services;
public sealed class TranslationQueueService : ITranslationQueueService
{
    private readonly ITranslationQueueRepository _repository;
    public TranslationQueueService(ITranslationQueueRepository repository)
    {
        _repository = repository;
    }

    private static TranslationQueueItem Item(AITranslationRecord a, TranslationQueueSource? source) =>
        new(a.Id, a.EntityType, a.EntityId, source?.DictionaryId, source?.Title ?? ("#" + a.EntityId), source?.Reading ?? "", source?.SenseOrder ?? 0, a.AIQualityStatus, a.Model, a.CompletedAt);
    public async Task<TranslationQueuePage> ListAsync(string type, long after, int limit, CancellationToken ct)
    {
        if (type is not ("Kanji" or "VocabularySense") || after < 0 || limit < 1 || limit > 50)
            throw new ArgumentException("Invalid translation queue filters.");
        var data = await _repository.ListAsync(type, after, limit + 1, ct);
        var rows = data.Items.Take(limit).ToArray();
        var sources = (await _repository.SourcesAsync(type, rows.Select(x => x.EntityId).ToArray(), ct)).ToDictionary(x => x.EntityId);
        return new(rows.Select(a => Item(a, sources.GetValueOrDefault(a.EntityId))).ToArray(), data.Total, data.Items.Count > limit ? rows.Last().Id : null);
    }

    public async Task<TranslationQueueDetail> DetailAsync(long id, CancellationToken ct)
    {
        var a = await _repository.FindAsync(id, ct) ?? throw new LearningMissingException();
        var source = (await _repository.SourcesAsync(a.EntityType, new[] { a.EntityId }, ct)).SingleOrDefault();
        var translated = new List<string>();
        var readable = false;
        try
        {
            using var json = JsonDocument.Parse(a.TranslationJson ?? "null");
            var node = json.RootElement;
            if (node.ValueKind == JsonValueKind.Object)
            {
                foreach (var p in node.EnumerateObject())
                    if (p.Name.Equals("VietnameseMeanings", StringComparison.OrdinalIgnoreCase))
                    {
                        node = p.Value;
                        break;
                    }
            }

            if (node.ValueKind == JsonValueKind.Array)
            {
                readable = true;
                translated = node.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!).Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
            }
        }
        catch (JsonException)
        {
        }

        return new(Item(a, source), source?.English ?? new(), source?.Vietnamese ?? new(), translated, readable, a.AIReviewJson is not null && a.AIReviewedAt is not null && a.AIReviewSourceHash is not null);
    }
}
