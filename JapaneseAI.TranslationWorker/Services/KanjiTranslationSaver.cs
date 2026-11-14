using System.Data;
using System.Text;
using System.Text.Json;
using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.TranslationWorker.Models;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.TranslationWorker.Services;

public sealed class KanjiTranslationSaver(JapaneseAIDbContext db)
{
    public async Task<bool> SaveAsync(
        KanjiTranslationResult result, bool dryRun = true, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.KanjiId <= 0)
            throw new ArgumentException("Invalid Kanji ID.");
        if (string.IsNullOrWhiteSpace(result.Provider) || string.IsNullOrWhiteSpace(result.Model))
            throw new ArgumentException("Provider and Model are required.");
        if (result.JlptLevel is < 1 or > 5)
            throw new ArgumentException("JLPT level must be between 1 and 5.");

        var meanings = Normalize(result.VietnameseMeanings, 500);
        var proposedReadings = result.ReadingGroups()
            .SelectMany(group => Normalize(group.Values, 100).Select(reading => (group.Type, Reading: reading)))
            .ToList();

        if (dryRun)
            return await ApplyAsync(dryRun: true);

        if (db.ChangeTracker.HasChanges())
            throw new InvalidOperationException("Use a context with no pending changes for Kanji translation.");

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        try
        {
            if (!await ApplyAsync(dryRun: false))
                return false;

            await transaction.CommitAsync(cancellationToken);
            return true;
        }
        finally
        {
            db.ChangeTracker.Clear();
        }

        async Task<bool> ApplyAsync(bool dryRun)
        {
            var kanji = await db.Kanjis.AsNoTracking().Where(k => k.Id == result.KanjiId)
                .Select(k => new
                {
                    k.JlptLevel,
                    ReadingTypes = k.Readings.Where(r => r.Reading.Trim() != "").Select(r => r.Type).ToList(),
                    HasVietnamese = k.Meanings.Any(m => m.Language == "vie")
                })
                .SingleOrDefaultAsync(cancellationToken)
                ?? throw new InvalidOperationException($"Kanji ID {result.KanjiId} does not exist.");

            var addMeanings = meanings.Count > 0 && !kanji.HasVietnamese &&
                !await db.AITranslationRecords.AnyAsync(a => a.EntityType == "Kanji" &&
                    a.EntityId == result.KanjiId && a.TargetLanguage == "vie", cancellationToken);
            var readings = proposedReadings.Where(r => !kanji.ReadingTypes.Contains(r.Type)).ToList();
            var level = kanji.JlptLevel is null or 0 ? result.JlptLevel : null;

            if (!addMeanings && readings.Count == 0 && level is null)
                return false;

            if (dryRun)
            {
                Console.WriteLine($"DRY-RUN: Kanji {result.KanjiId}");
                if (addMeanings)
                    Console.WriteLine($"  Vietnamese: {string.Join("; ", meanings)}");
                foreach (var group in readings.GroupBy(r => r.Type))
                    Console.WriteLine($"  {group.Key}: {string.Join("; ", group.Select(r => r.Reading))}");
                if (level.HasValue)
                    Console.WriteLine($"  Estimated JLPT: N{level}");
                return true;
            }

            if (level.HasValue)
                await db.Kanjis.Where(k => k.Id == result.KanjiId && (k.JlptLevel == null || k.JlptLevel == 0))
                    .ExecuteUpdateAsync(update => update.SetProperty(k => k.JlptLevel, level), cancellationToken);

            db.KanjiReadings.AddRange(readings.Select(r => new KanjiReading
            {
                KanjiId = result.KanjiId, Type = r.Type, Reading = r.Reading
            }));

            if (addMeanings)
            {
                db.KanjiMeanings.AddRange(meanings.Select(m => new KanjiMeaning
                {
                    KanjiId = result.KanjiId, Language = "vie", Meaning = m
                }));

                var now = DateTime.UtcNow;
                db.AITranslationRecords.Add(new AITranslationRecord
                {
                    EntityType = "Kanji", EntityId = result.KanjiId, TargetLanguage = "vie",
                    Provider = result.Provider, Model = result.Model, Status = "Completed",
                    ReviewStatus = "PendingReview", TranslationJson = JsonSerializer.Serialize(meanings),
                    AttemptCount = 1, CreatedAt = now, UpdatedAt = now, CompletedAt = now
                });
            }

            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
    }

    private static List<string> Normalize(List<string> values, int maxLength)
    {
        if (values is null || values.Any(value => string.IsNullOrWhiteSpace(value) || value.Trim().Length > maxLength))
            throw new ArgumentException($"Kanji data must have non-blank entries up to {maxLength} characters.");
        return values.Select(value => value.Trim().Normalize(NormalizationForm.FormC))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }
}
