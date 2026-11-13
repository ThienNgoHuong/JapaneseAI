
using System.Text.Json;
using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.TranslationWorker.Models;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.TranslationWorker.Services;

public sealed class KanjiTranslationSaver
{
    private readonly JapaneseAIDbContext _db;

    public KanjiTranslationSaver(JapaneseAIDbContext db)
    {
        _db = db;
    }

    public async Task<bool> SaveAsync(KanjiTranslationResult result, bool dryRun = true, CancellationToken cancellationToken = default)
    {
        // 1. Kiểm tra dữ liệu trước khi mở transaction.
        if (result.KanjiId <= 0)
            throw new ArgumentException("Invalid Kanji ID.");

        if (string.IsNullOrWhiteSpace(result.Provider) ||
            string.IsNullOrWhiteSpace(result.Model))
            throw new ArgumentException("Provider and Model are required.");

        if (result.VietnameseMeanings is null ||
            result.VietnameseMeanings.Count == 0)
            throw new ArgumentException("Vietnamese meanings are required.");

        if (result.VietnameseMeanings.Any(
            m => string.IsNullOrWhiteSpace(m)))
            throw new ArgumentException("Empty meaning is not allowed.");

        var meanings = result.VietnameseMeanings
            .Select(m => m.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (meanings.Any(m => m.Length > 500))
            throw new ArgumentException(
                "Kanji meaning exceeds 500 characters.");

        // 2. Kiểm tra Kanji tồn tại.
        var exists = await _db.Kanjis
            .AsNoTracking()
            .AnyAsync(
                k => k.Id == result.KanjiId,
                cancellationToken);

        if (!exists)
            throw new InvalidOperationException(
                $"Kanji ID {result.KanjiId} does not exist.");

        // 3. Kiểm tra đã có nghĩa tiếng Việt chưa.
        var hasVietnamese = await _db.KanjiMeanings
            .AsNoTracking()
            .AnyAsync(
                m => m.KanjiId == result.KanjiId &&
                     m.Language == "vie",
                cancellationToken);

        if (hasVietnamese)
        {
            Console.WriteLine(
                $"SKIPPED: Kanji {result.KanjiId} already has Vietnamese meanings.");
            return false;
        }

        // 4. Kiểm tra bản ghi theo dõi đã tồn tại.
        var hasRecord = await _db.AITranslationRecords
            .AsNoTracking()
            .AnyAsync(
                r => r.EntityType == "Kanji" &&
                     r.EntityId == result.KanjiId &&
                     r.TargetLanguage == "vie",
                cancellationToken);

        if (hasRecord)
        {
            Console.WriteLine(
                $"SKIPPED: Kanji {result.KanjiId} already has an AI translation record.");
            return false;
        }

        // 5. DRY-RUN: Không thay đổi database.
        if (dryRun)
        {
            Console.WriteLine(
                $"DRY-RUN: Kanji {result.KanjiId} would save {meanings.Count} meanings.");

            foreach (var meaning in meanings)
                Console.WriteLine($"  + {meaning}");

            return true;
        }

        // 6. Bắt đầu transaction.
        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable,
                cancellationToken);

        try
        {
            // Kiểm tra lại bên trong transaction.
            var alreadyTranslated = await _db.KanjiMeanings
                .AnyAsync(
                    m => m.KanjiId == result.KanjiId &&
                         m.Language == "vie",
                    cancellationToken);

            var recordExists = await _db.AITranslationRecords
                .AnyAsync(
                    r => r.EntityType == "Kanji" &&
                         r.EntityId == result.KanjiId &&
                         r.TargetLanguage == "vie",
                    cancellationToken);

            if (alreadyTranslated || recordExists)
            {
                await transaction.RollbackAsync(cancellationToken);

                Console.WriteLine(
                    $"SKIPPED: Kanji {result.KanjiId} was already processed.");

                return false;
            }

            // 7. Thêm các nghĩa tiếng Việt.
            foreach (var meaning in meanings)
            {
                _db.KanjiMeanings.Add(new KanjiMeaning
                {
                    KanjiId = result.KanjiId,
                    Language = "vie",
                    Meaning = meaning
                });
            }

            // 8. Thêm bản ghi theo dõi AI.
            var now = DateTime.UtcNow;

            _db.AITranslationRecords.Add(new AITranslationRecord
            {
                EntityType = "Kanji",
                EntityId = result.KanjiId,
                TargetLanguage = "vie",
                Provider = result.Provider,
                Model = result.Model,
                Status = "Completed",
                ReviewStatus = "PendingReview",
                TranslationJson = JsonSerializer.Serialize(meanings),
                AttemptCount = 1,
                CreatedAt = now,
                UpdatedAt = now,
                CompletedAt = now
            });

            // 9. Lưu cả hai bảng cùng transaction.
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            Console.WriteLine(
                $"SAVED: Kanji {result.KanjiId} ({meanings.Count} meanings).");

            return true;
        }
        catch
        {
            await transaction.RollbackAsync(
                CancellationToken.None);

            throw;
        }
    }
}
