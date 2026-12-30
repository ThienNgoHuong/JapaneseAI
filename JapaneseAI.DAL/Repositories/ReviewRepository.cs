using System.Data;
using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace JapaneseAI.DAL.Repositories;
public sealed class ReviewRepository : IReviewRepository
{
    private readonly JapaneseAIDbContext _context;
    private readonly DbContextOptions<JapaneseAIDbContext> _options;
    public ReviewRepository(JapaneseAIDbContext context, DbContextOptions<JapaneseAIDbContext> options)
    {
        _context = context;
        _options = options;
    }

    public bool CanSave =>
        Environment.GetEnvironmentVariable("ENABLE_HUMAN_REVIEW_TEST_WRITE") == "YES" && _context.Database.IsNpgsql() && _context.Database.GetDbConnection().Database == "japanese_ai_test_db";

    private static IQueryable<AITranslationRecord> Pending(JapaneseAIDbContext db) =>
        db.AITranslationRecords.AsNoTracking().Where(a => a.EntityType == "Kanji" && a.TargetLanguage == "vie" && a.Status == "Completed" && a.ReviewStatus == "PendingReview" && (a.AIQualityStatus == "Approved" || a.AIQualityStatus == "NeedsReview") && a.AIReviewJson != null && a.AIReviewedAt != null && a.AIReviewSourceHash != null);
    public Task<List<ReviewQueueItem>> ListAsync(int after, bool needsReview, int limit, CancellationToken token) => (
        from audit in Pending(_context)
        join kanji in _context.Kanjis.AsNoTracking() on audit.EntityId equals kanji.Id
        where kanji.Id > after && (!needsReview || audit.AIQualityStatus == "NeedsReview")
        orderby kanji.Id
        select new ReviewQueueItem(kanji.Id, kanji.Literal, audit.AIQualityStatus)).Take(limit).ToListAsync(token);
    public async Task<ReviewSnapshot> ReadAsync(int id, CancellationToken token)
    {
        await using var db = new JapaneseAIDbContext(_options);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, token);
        await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY", token);
        return await Read(db, id, false, token);
    }

    private static async Task<ReviewSnapshot> Read(JapaneseAIDbContext db, int id, bool lockAudit, CancellationToken token)
    {
        var literal = await db.Kanjis.AsNoTracking().Where(x => x.Id == id).Select(x => x.Literal).SingleOrDefaultAsync(token);
        var audit = lockAudit ? await db.AITranslationRecords.FromSqlInterpolated($"SELECT * FROM \"AITranslationRecords\" WHERE \"EntityType\"='Kanji' AND \"EntityId\"={id} AND \"TargetLanguage\"='vie' FOR UPDATE").SingleOrDefaultAsync(token) : await db.AITranslationRecords.AsNoTracking().SingleOrDefaultAsync(x => x.EntityType == "Kanji" && x.EntityId == id && x.TargetLanguage == "vie", token);
        var meanings = await db.KanjiMeanings.AsNoTracking().Where(x => x.KanjiId == id).OrderBy(x => x.Id).Select(x => new { x.Language, x.Meaning }).ToListAsync(token);
        return new(literal, audit, meanings.Where(x => x.Language == "eng").Select(x => x.Meaning).ToList(), meanings.Where(x => x.Language == "vie").Select(x => x.Meaning).ToList());
    }

    public async Task<ReviewStoreResult> SaveTestAsync(
        int id,
        string decision,
        string reviewJson,
        Func<ReviewSnapshot, IReadOnlyList<string>> validate,
        CancellationToken token)
    {
        if (!CanSave)
            return new(false, ["Human Review writes are available only on the enabled test database."]);
        await using var db = new JapaneseAIDbContext(_options);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
        try
        {
            await using var check = db.Database.GetDbConnection().CreateCommand();
            check.Transaction = tx.GetDbTransaction();
            check.CommandText = "SELECT current_database()";
            if (!Equals(await check.ExecuteScalarAsync(token), "japanese_ai_test_db"))
                return new(false, ["Unexpected database target."]);
            var snapshot = await Read(db, id, true, token);
            if (snapshot.Audit is null || snapshot.Audit.ReviewStatus != "PendingReview")
                return new(false, ["This audit is no longer pending. Reload the review queue."]);
            var errors = validate(snapshot);
            if (errors.Count > 0)
                return new(false, errors.ToList());
            var changed = await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE \"AITranslationRecords\" SET \"ReviewStatus\"={decision},\"HumanReviewJson\"={reviewJson},\"UpdatedAt\"={DateTime.UtcNow} WHERE \"Id\"={snapshot.Audit.Id} AND \"ReviewStatus\"='PendingReview' AND \"HumanReviewJson\" IS NULL", token);
            if (changed != 1)
                return new(false, ["A decision has already been recorded for this audit."]);
            await tx.CommitAsync(token);
            return new(true, []);
        }
        catch (PostgresException e) when (e.SqlState is "40001" or "40P01")
        {
            return new(false, ["The review changed during saving. Reload the review queue."]);
        }
    }
}
