using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.DAL.Repositories;
public sealed class SrsRepository : ISrsRepository
{
    private readonly JapaneseAIDbContext db;
    public SrsRepository(JapaneseAIDbContext context)
    {
        db = context;
    }

    public Task<List<Flashcard>> CardsAsync(Guid owner, Guid? deck, CancellationToken ct) =>
        db.Flashcards.AsNoTracking().Where(x => x.Deck.OwnerId == owner && (deck == null || x.DeckId == deck)).ToListAsync(ct);
    public async Task<Flashcard?> CardForUpdateAsync(Guid owner, Guid card, CancellationToken ct)
    {
        if (db.Database.IsNpgsql())
            await db.Database.ExecuteSqlInterpolatedAsync($@"SELECT c.""Id"" FROM ""Flashcards"" c JOIN ""FlashcardDecks"" d ON d.""Id""=c.""DeckId"" WHERE c.""Id""={card} AND d.""OwnerId""={owner} FOR UPDATE OF c", ct);
        return await db.Flashcards.AsNoTracking().SingleOrDefaultAsync(x => x.Id == card && x.Deck.OwnerId == owner, ct);
    }

    public Task<List<SrsState>> StatesAsync(Guid owner, CancellationToken ct) => db.Set<SrsState>().AsNoTracking().Where(x => x.OwnerId == owner).ToListAsync(ct);
    public Task<SrsState?> StateAsync(Guid owner, Guid card, CancellationToken ct) => db.Set<SrsState>().SingleOrDefaultAsync(x => x.OwnerId == owner && x.CardId == card, ct);
    public Task<int> NewCountAsync(Guid owner, DateOnly date, CancellationToken ct) =>
        db.Set<SrsReview>().CountAsync(x => x.OwnerId == owner && x.LocalDate == date && x.WasNew, ct);
    public Task<SrsReview?> ReviewAsync(Guid owner, Guid operation, CancellationToken ct) =>
        db.Set<SrsReview>().AsNoTracking().SingleOrDefaultAsync(x => x.OwnerId == owner && x.Id == operation, ct);
    public void Add(SrsState state) => db.Add(state);
    public void Add(SrsReview review) => db.Add(review);
}
