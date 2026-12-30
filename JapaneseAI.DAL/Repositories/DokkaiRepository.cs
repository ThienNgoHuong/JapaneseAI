using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.DAL.Repositories;
public sealed class DokkaiRepository : IDokkaiRepository
{
    private readonly JapaneseAIDbContext _db;
    public DokkaiRepository(JapaneseAIDbContext db)
    {
        _db = db;
    }

    public async Task<T> Locked<T>(Func<Task<T>> action, CancellationToken ct)
    {
        _db.ChangeTracker.Clear();
        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        await _db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(741928301)", ct);
        var result = await action();
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return result;
    }

    public async Task<DokkaiSettings> Settings(CancellationToken ct)
    {
        var s = await _db.Set<DokkaiSettings>().SingleOrDefaultAsync(ct);
        if (s is null)
        {
            s = new();
            _db.Add(s);
        }

        return s;
    }

    public Task<DokkaiSettings?> SettingsReadOnly(CancellationToken ct) =>
        _db.Set<DokkaiSettings>().AsNoTracking().SingleOrDefaultAsync(ct);

    public Task<List<DokkaiJob>> Jobs(Guid? owner, CancellationToken ct) =>
        _db.Set<DokkaiJob>().Where(x => owner == null || x.OwnerId == owner).OrderByDescending(x => x.CreatedAt).ToListAsync(ct);
    public Task<List<DokkaiArticle>> Articles(Guid? owner, CancellationToken ct) =>
        _db.Set<DokkaiArticle>().Where(x => owner == null || x.OwnerId == owner || _db.Set<DokkaiAttempt>().Any(a => a.OwnerId == owner && a.ArticleId == x.Id)).OrderByDescending(x => x.CreatedAt).ToListAsync(ct);
    public Task<List<DokkaiArticle>> ArticlesByIds(IEnumerable<Guid> ids, CancellationToken ct)
    {
        var set = ids.Distinct().ToArray();
        return set.Length == 0
            ? Task.FromResult(new List<DokkaiArticle>())
            : _db.Set<DokkaiArticle>().AsNoTracking().Where(x => set.Contains(x.Id)).ToListAsync(ct);
    }
    public Task<List<DokkaiAttempt>> Attempts(Guid owner, CancellationToken ct) =>
        _db.Set<DokkaiAttempt>().Where(x => x.OwnerId == owner).OrderByDescending(x => x.CreatedAt).ToListAsync(ct);
    public Task<DokkaiArticle?> Article(Guid id, CancellationToken ct) => _db.Set<DokkaiArticle>().SingleOrDefaultAsync(x => x.Id == id, ct);
    public Task<DokkaiAttempt?> Attempt(Guid owner, Guid id, CancellationToken ct) => _db.Set<DokkaiAttempt>().SingleOrDefaultAsync(x => x.Id == id && x.OwnerId == owner, ct);
    public Task<List<DokkaiReport>> Reports(CancellationToken ct) => _db.Set<DokkaiReport>().OrderByDescending(x => x.CreatedAt).Take(500).ToListAsync(ct);
    public Task<List<DokkaiUsage>> Usage(CancellationToken ct) => _db.Set<DokkaiUsage>().OrderByDescending(x => x.CreatedAt).Take(1000).ToListAsync(ct);
    public async Task<string[]> References(int level, string topic, CancellationToken ct)
    {
        var result = new List<string>();
        var words = _db.Vocabularies.AsNoTracking().Where(x => x.JlptLevel == level);
        var related = string.IsNullOrWhiteSpace(topic)
            ? []
            : await words
                .Where(x => x.Meaning.Contains(topic) || x.Word.Contains(topic))
                .OrderBy(_ => EF.Functions.Random())
                .Select(x => x.Word)
                .Take(6)
                .ToListAsync(ct);
        if (related.Count < 6)
        {
            var exclude = related;
            related.AddRange(await words
                .Where(x => !exclude.Contains(x.Word))
                .OrderBy(_ => EF.Functions.Random())
                .Select(x => x.Word)
                .Take(6 - related.Count)
                .ToListAsync(ct));
        }

        result.AddRange(related.Select(x => $"N{level} word: {x}"));
        var grammars = await _db.GrammarPoints.AsNoTracking()
            .Where(x => x.JlptLevel == level)
            .OrderBy(_ => EF.Functions.Random())
            .Select(x => new { x.Title, x.ShortExplanation })
            .Take(4)
            .ToListAsync(ct);
        foreach (var g in grammars)
        {
            var summary = g.ShortExplanation.Length > 80 ? g.ShortExplanation[..80] + "…" : g.ShortExplanation;
            result.Add($"N{level} grammar: {g.Title} ({summary})");
        }

        return result.ToArray();
    }

    public void Add<T>(T entity)
        where T : class => _db.Add(entity);
    public async Task<bool> LeaseActive(Guid id, Guid token, CancellationToken ct)
    {
        // Independent instance of the SAME unified context: cancellation polling must not
        // access the request-scoped DbContext concurrently with reference retrieval.
        await using var read = new JapaneseAIDbContext(new DbContextOptionsBuilder<JapaneseAIDbContext>().UseNpgsql(_db.Database.GetConnectionString()).Options);
        return await read.Set<DokkaiJob>().AsNoTracking().AnyAsync(x => x.Id == id && x.LeaseToken == token && x.Status == "Running", ct);
    }

    public Task Save(CancellationToken ct) => _db.SaveChangesAsync(ct);
}
