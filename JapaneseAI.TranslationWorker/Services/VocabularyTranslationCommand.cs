using System.Data;
using System.Net.Http.Json;
using System.Text.Json;
using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace JapaneseAI.TranslationWorker.Services;
public static class VocabularyTranslationCommand
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true
    };
    public static async Task<int> RunAsync(string[] args, CancellationToken token)
    {
        try
        {
            var flags = new HashSet<string>
            {
                "--apply"
            };
            var options = new Dictionary<string, string>(StringComparer.Ordinal);
            var apply = false;
            for (var i = 1; i < args.Length; i++)
            {
                if (flags.Contains(args[i]))
                {
                    apply = true;
                    continue;
                }

                if (args[i] is not ("--limit" or "--after" or "--report" or "--max-writes" or "--request-size" or "--sense-ids") || i + 1 >= args.Length || !options.TryAdd(args[i], args[++i]))
                    throw new ArgumentException("Use --vocabulary [--limit 10] [--after 0] [--request-size 50] [--sense-ids 1,2,...] --report <file.jsonl> [--apply --max-writes 10].");
            }

            int Number(string key, int fallback, int min, int max) =>
                !options.TryGetValue(key, out var raw) ? fallback : int.TryParse(raw, out var value) && value >= min && value <= max ? value : throw new ArgumentException($"Invalid {key} ({min}..{max}).");
            var limit = Number("--limit", 10, 1, 10000);
            var requestSize = Number("--request-size", 50, 1, 50);
            var senseIds = ParseSenseIds(options.GetValueOrDefault("--sense-ids"));
            var after = Number("--after", 0, 0, int.MaxValue);
            var maxWrites = Number("--max-writes", 10, 1, 10000);
            var path = Path.GetFullPath(options.GetValueOrDefault("--report", "vocabulary-translations.jsonl"));
            if (apply && Environment.GetEnvironmentVariable("ENABLE_VOCABULARY_DB_WRITE") != "YES")
                throw new InvalidOperationException("Apply requires ENABLE_VOCABULARY_DB_WRITE=YES.");
            var config = WorkerConfiguration.Load();
            var connectionString = config.GetConnectionString("DefaultConnection");
            if (string.IsNullOrWhiteSpace(connectionString))
                throw new InvalidOperationException("Missing ConnectionStrings__DefaultConnection.");
            var connection = new NpgsqlConnectionStringBuilder(connectionString);
            if (!apply)
                connection.Options = "-c default_transaction_read_only=on";
            Console.WriteLine($"Vocabulary database: {connection.Database}; mode: {(apply ? "APPLY" : "DRY RUN")}; report: {path}");
            await using var db = new JapaneseAIDbContext(new DbContextOptionsBuilder<JapaneseAIDbContext>().UseNpgsql(connection.ConnectionString).Options);
            if (apply)
                return await ApplyAsync(db, path, maxWrites, token);
            return await TranslateAsync(db, path, after, limit, requestSize, senseIds, token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            Console.WriteLine("Stopped. Completed report rows are preserved; rerun to resume.");
            return 130;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or InvalidDataException or FileNotFoundException)
        {
            Console.Error.WriteLine($"Vocabulary worker: {ex.Message}");
            return 1;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Vocabulary worker failed: {ex.GetType().Name}");
            return 1;
        }
    }

    internal static int[]? ParseSenseIds(string? raw)
    {
        if (raw is null)
            return null;
        var values = raw.Split(',');
        if (values.Length is < 1 or > 1000 || values.Any(v => !int.TryParse(v, out var id) || id <= 0))
            throw new ArgumentException("sense-ids requires 1-1000 positive integer IDs.");
        var ids = values.Select(int.Parse).ToArray();
        if (ids.Distinct().Count() != ids.Length)
            throw new ArgumentException("Duplicate sense IDs are not allowed.");
        return ids;
    }

    private static async Task<int> TranslateAsync(
        JapaneseAIDbContext db,
        string path,
        int after,
        int limit,
        int requestSize,
        int[]? senseIds,
        CancellationToken token)
    {
        var settings = WorkerConfiguration.Load();
        var key = WorkerConfiguration.ApiKey(settings);
        if (string.IsNullOrWhiteSpace(key))
            throw new InvalidOperationException("Missing GEMINI_API_KEY.");
        var model = WorkerConfiguration.Model(settings) ?? "gemini-3.5-flash-lite";
        var saved = await ReadReportAsync(path, token);
        var completed = saved.Select(e => e.SourceHash).ToHashSet(StringComparer.Ordinal);
        using var http = new HttpClient
        {
            Timeout = TimeSpan.FromMinutes(2)
        };
        var translator = new VocabularyGeminiBatchTranslator(http, key, model, usage: WorkerAiUsage.Create(settings));
        Console.WriteLine($"[CONFIG] Gemini request size={requestSize}; sense attempt limit={limit}; DB writes=0");
        var accepted = 0;
        var failed = 0;
        var resumed = 0;
        var cursor = after;
        var pending = new List<VocabularyTranslationSource>();
        await using var writer = new StreamWriter(path, append: true)
        {
            AutoFlush = true
        };
        async Task FlushAsync()
        {
            var results = await translator.TranslateAsync(pending, token);
            foreach (var source in pending)
            {
                if (results.TryGetValue(source.SenseId, out var meanings))
                {
                    var hash = VocabularyTranslationPolicy.Hash(source);
                    var entry = new VocabularyTranslationEntry(source, hash, meanings, model);
                    await writer.WriteLineAsync(JsonSerializer.Serialize(entry).AsMemory(), token);
                    completed.Add(hash);
                    accepted++;
                    Console.WriteLine($"[OK] sense={source.SenseId} word={source.Word}; translated={accepted}; failed={failed}; writes=0");
                }
                else
                {
                    failed++;
                    Console.Error.WriteLine($"[FAILED] sense={source.SenseId}; retries exhausted; rerun without --after to retry.");
                }
            }

            pending.Clear();
        }

        while (accepted + failed < limit)
        {
            var senses = await db.VocabularySenses.AsNoTracking().Include(s => s.Vocabulary).Include(s => s.Glosses).Where(s => s.Id > cursor && !s.Glosses.Any(g => g.Language == "vie" && g.Meaning.Trim() != "")).Where(s => senseIds == null || senseIds.Contains(s.Id)).OrderBy(s => s.Id).Take(100).ToListAsync(token);
            if (senses.Count == 0)
                break;
            foreach (var sense in senses)
            {
                token.ThrowIfCancellationRequested();
                cursor = sense.Id;
                var source = VocabularyTranslationPolicy.Source(sense);
                if (source is null)
                    continue;
                if (completed.Contains(VocabularyTranslationPolicy.Hash(source)))
                {
                    resumed++;
                    continue;
                }

                pending.Add(source);
                if (pending.Count == requestSize || accepted + failed + pending.Count >= limit)
                    await FlushAsync();
                if (accepted + failed >= limit)
                    break;
            }

            if (pending.Count > 0)
                await FlushAsync();
        }

        Console.WriteLine($"GEMINI REQUESTS: {translator.RequestCount} (excluding HTTP transport retries)");
        Console.WriteLine($"SUMMARY translated={accepted}; failed={failed}; resumed={resumed}; lastSenseId={cursor}; DB writes=0");
        return failed == 0 ? 0 : 1;
    }

    internal static async Task<string[]> TranslateSenseAsync(
        HttpClient http,
        string key,
        string model,
        VocabularyTranslationSource source,
        CancellationToken token,
        JapaneseAI.BLL.Interfaces.IAiUsageService? usage = null)
    {
        var result = await new VocabularyGeminiBatchTranslator(http, key, model, usage: usage).TranslateAsync([source], token);
        return result.TryGetValue(source.SenseId, out var meanings) ? meanings : throw new InvalidDataException("No valid translation returned for the requested sense.");
    }

    private static async Task<List<VocabularyTranslationEntry>> ReadReportAsync(string path, CancellationToken token)
    {
        var entries = new List<VocabularyTranslationEntry>();
        if (!File.Exists(path))
            return entries;
        using var reader = File.OpenText(path);
        while (await reader.ReadLineAsync(token) is { } line)
        {
            var entry = JsonSerializer.Deserialize<VocabularyTranslationEntry>(line, Json) ?? throw new InvalidDataException("Invalid report row.");
            if (entry.SourceHash != VocabularyTranslationPolicy.Hash(entry.Source) || string.IsNullOrWhiteSpace(entry.Model))
                throw new InvalidDataException("Invalid source hash/model.");
            VocabularyTranslationPolicy.Validate(entry.VietnameseMeanings);
            entries.Add(entry);
        }

        return entries;
    }

    internal static async Task<int> ApplyAsync(JapaneseAIDbContext db, string path, int maxWrites, CancellationToken token)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException("Report is required.");
        var entries = await ReadReportAsync(path, token);
        var writes = 0;
        var skipped = 0;
        foreach (var entry in entries)
        {
            if (writes >= maxWrites)
                break;
            // Serializable transactions prevent concurrent workers from inserting duplicate translations.
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
            var sense = await db.VocabularySenses.Include(s => s.Vocabulary).Include(s => s.Glosses).SingleOrDefaultAsync(s => s.Id == entry.Source.SenseId, token);
            var current = sense is null ? null : VocabularyTranslationPolicy.Source(sense);
            if (current is null || VocabularyTranslationPolicy.Hash(current) != entry.SourceHash)
            {
                skipped++;
                Console.WriteLine($"[SKIP] sense={entry.Source.SenseId}: already translated, missing or source changed.");
                await tx.RollbackAsync(token);
                db.ChangeTracker.Clear();
                continue;
            }

            var meanings = VocabularyTranslationPolicy.Validate(entry.VietnameseMeanings);
            for (var i = 0; i < meanings.Length; i++)
                db.VocabularyGlosses.Add(new VocabularyGloss { VocabularySenseId = sense!.Id, Language = "vie", Meaning = meanings[i], SortOrder = i });
            // Separate entity type keeps vocabulary senses out of Kanji audit workflows.
            var audit = await db.AITranslationRecords.SingleOrDefaultAsync(a => a.EntityType == "VocabularySense" && a.EntityId == sense!.Id && a.TargetLanguage == "vie", token);
            if (audit is null)
            {
                audit = new AITranslationRecord
                {
                    EntityType = "VocabularySense",
                    EntityId = sense!.Id
                };
                db.AITranslationRecords.Add(audit);
            }

            audit.Provider = "Gemini";
            audit.Model = entry.Model;
            audit.Status = "Completed";
            audit.ReviewStatus = "PendingReview";
            audit.AIQualityStatus = "NotReviewed";
            audit.AIReviewJson = null;
            audit.AIReviewedAt = null;
            audit.AIReviewSourceHash = null;
            audit.TranslationJson = JsonSerializer.Serialize(entry);
            audit.ErrorMessage = null;
            audit.AttemptCount++;
            audit.CompletedAt = audit.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(token);
            await tx.CommitAsync(token);
            writes++;
            db.ChangeTracker.Clear();
            Console.WriteLine($"[SAVED] sense={entry.Source.SenseId}; writes={writes}/{maxWrites}");
        }

        Console.WriteLine($"SUMMARY savedSenses={writes}; skipped={skipped}; maximumWrites={maxWrites}; Gemini calls=0");
        return 0;
    }
}
