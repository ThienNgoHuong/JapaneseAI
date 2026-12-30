using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.DAL.Repositories;
public sealed class WritingPracticeRepository : IWritingPracticeRepository
{
    private readonly JapaneseAIDbContext _context;
    public WritingPracticeRepository(JapaneseAIDbContext context)
    {
        _context = context;
    }

    public Task<WritingAttempt?> FindAsync(Guid owner, Guid operation, CancellationToken ct) =>
        _context.Set<WritingAttempt>().SingleOrDefaultAsync(x => x.OwnerId == owner && x.OperationId == operation, ct);
    public Task<bool> SymbolExistsAsync(string script, string symbol, CancellationToken ct) =>
        script == "kanji" ? _context.Kanjis.AnyAsync(x => x.Literal == symbol, ct) : _context.KanaCharacters.AnyAsync(x => x.Script == script && x.Symbol == symbol, ct);
    public void Add(WritingAttempt attempt) => _context.Add(attempt);
    public async Task<WritingTotals> ProgressAsync(Guid owner, string? script, DateOnly today, CancellationToken ct)
    {
        var query = _context.Set<WritingAttempt>().AsNoTracking().Where(x => x.OwnerId == owner);
        if (script is not null)
            query = query.Where(x => x.Script == script);
        return new(await query.CountAsync(ct), await query.Select(x => x.Symbol).Distinct().CountAsync(ct), await query.CountAsync(x => x.LocalDate == today, ct), await query.OrderByDescending(x => x.CompletedAt).ThenBy(x => x.Id).FirstOrDefaultAsync(ct));
    }
}
