using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace JapaneseAI.DAL.Repositories;
public sealed class FlashcardRepository : IFlashcardRepository
{
    private readonly JapaneseAIDbContext _db;
    public FlashcardRepository(JapaneseAIDbContext db)
    {
        _db = db;
    }

    private IQueryable<FlashcardDeck> Decks(Guid owner) => _db.FlashcardDecks.Where(x => x.OwnerId == owner);
    private IQueryable<Flashcard> Cards(Guid owner) => _db.Flashcards.Where(x => x.Deck.OwnerId == owner);
    public async Task<List<(FlashcardDeck Deck, int Count)>> ListAsync(Guid owner, CancellationToken token)
    {
        var rows = await Decks(owner).AsNoTracking().OrderByDescending(x => x.UpdatedAt).ThenBy(x => x.Id).Select(x => new { Deck = x, Count = x.Cards.Count }).ToListAsync(token);
        return rows.Select(x => (x.Deck, x.Count)).ToList();
    }

    public Task<FlashcardDeck?> DeckAsync(Guid owner, Guid id, bool tracking, CancellationToken token) =>
        (tracking ? Decks(owner) : Decks(owner).AsNoTracking()).SingleOrDefaultAsync(x => x.Id == id, token);
    public Task<Flashcard?> CardAsync(Guid owner, Guid id, CancellationToken token) => Cards(owner).SingleOrDefaultAsync(x => x.Id == id, token);
    public Task<int> CountAsync(Guid owner, Guid deckId, CancellationToken token) => Cards(owner).CountAsync(x => x.DeckId == deckId, token);
    public Task<bool> DuplicateAsync(Guid owner, Guid deckId, string fingerprint, Guid except, CancellationToken token) =>
        Cards(owner).AnyAsync(x => x.DeckId == deckId && x.Fingerprint == fingerprint && x.Id != except, token);
    public async Task<(List<Flashcard> Items, int Total)> PageAsync(Guid owner, Guid deckId, string query, int offset, int limit, CancellationToken token)
    {
        var rows = Cards(owner).AsNoTracking().Where(x => x.DeckId == deckId);
        if (query.Length > 0)
        {
            var pattern = "%" + query.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            rows = rows.Where(x => EF.Functions.ILike(x.Front, pattern, "\\") || EF.Functions.ILike(x.Back, pattern, "\\") || EF.Functions.ILike(x.Reading, pattern, "\\"));
        }

        var total = await rows.CountAsync(token);
        return (await rows.OrderBy(x => x.CreatedAt).ThenBy(x => x.Id).Skip(offset).Take(limit).ToListAsync(token), total);
    }

    public void Add(FlashcardDeck deck) => _db.Add(deck);
    public void Add(Flashcard card) => _db.Add(card);
    public void Remove(FlashcardDeck deck) => _db.Remove(deck);
    public void Remove(Flashcard card) => _db.Remove(card);
    public async Task SaveAsync(CancellationToken token)
    {
        try
        {
            await _db.SaveChangesAsync(token);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new DataConflictException("Nội dung đã thay đổi ở cửa sổ khác. Hãy tải lại trước khi lưu.");
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: "23505" })
        {
            throw new DataConflictException("Thẻ này đã có trong bộ thẻ.");
        }
    }
}
