using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.DAL.Repositories;
public sealed record VocabularyJlptSource(int Id, string Word, string Reading, string[] Meanings)
{
    public string Hash() => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(this))));
}

public sealed record VocabularyJlptReceipt(VocabularyJlptSource Source, int Level, string SourceHash);
public sealed class VocabularyJlptRepository(JapaneseAIDbContext db)
{
    public Task<int> CountAsync(CancellationToken ct, int after = 0) =>
        db.Vocabularies.CountAsync(x => x.Id > after && (x.JlptLevel == null || x.JlptLevel == 0), ct);
    public async Task<List<VocabularyJlptSource>> PageAsync(int after, int limit, CancellationToken ct)
    {
        var rows = await db.Vocabularies.AsNoTracking().Where(x => x.Id > after && (x.JlptLevel == null || x.JlptLevel == 0)).OrderBy(x => x.Id).Take(limit).Select(x => new { x.Id, x.Word, x.Reading, Meanings = x.Senses.SelectMany(s => s.Glosses.Where(g => g.Language == "eng").OrderBy(g => g.SortOrder).Select(g => g.Meaning)).Take(3).ToArray(), x.Meaning }).ToListAsync(ct);
        return rows.Select(x => new VocabularyJlptSource(x.Id, x.Word, x.Reading, (x.Meanings.Length > 0 ? x.Meanings : [x.Meaning]).Where(m => !string.IsNullOrWhiteSpace(m)).ToArray())).ToList();
    }

    public async Task<int> ApplyAsync(IReadOnlyList<VocabularyJlptReceipt> receipts, string model, CancellationToken ct)
    {
        if (receipts.Select(x => x.Source.Id).Distinct().Count() != receipts.Count || receipts.Any(x => x.Level is < 1 or > 5 || x.Source.Hash() != x.SourceHash))
            throw new InvalidDataException("Invalid JLPT receipts.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var writes = 0;
        foreach (var receipt in receipts.OrderBy(x => x.Source.Id))
        {
            var source = receipt.Source;
            // Conditional update protects existing levels and changes made while Gemini was responding.
            var changed = await db.Vocabularies.Where(x => x.Id == source.Id && (x.JlptLevel == null || x.JlptLevel == 0) && x.Word == source.Word && x.Reading == source.Reading).ExecuteUpdateAsync(set => set.SetProperty(x => x.JlptLevel, (int?)receipt.Level), ct);
            if (changed == 0)
                continue;
            var audit = await db.AITranslationRecords.SingleOrDefaultAsync(x => x.EntityType == "VocabularyJlpt" && x.EntityId == source.Id && x.TargetLanguage == "jlpt", ct);
            if (audit is null)
            {
                audit = new()
                {
                    EntityType = "VocabularyJlpt",
                    EntityId = source.Id,
                    TargetLanguage = "jlpt"
                };
                db.Add(audit);
            }

            audit.Provider = "Gemini";
            audit.Model = model;
            audit.Status = "Completed";
            audit.ReviewStatus = "PendingReview";
            audit.AIQualityStatus = "NotReviewed";
            audit.TranslationJson = JsonSerializer.Serialize(new
            {
                jlptLevel = receipt.Level,
                estimated = true,
                sourceHash = receipt.SourceHash
            });
            audit.ErrorMessage = null;
            audit.AttemptCount++;
            audit.UpdatedAt = DateTime.UtcNow;
            audit.CompletedAt = DateTime.UtcNow;
            writes++;
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        db.ChangeTracker.Clear();
        return writes;
    }
}
