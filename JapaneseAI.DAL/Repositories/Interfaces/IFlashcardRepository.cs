using JapaneseAI.DAL.Entities;

namespace JapaneseAI.DAL.Repositories.Interfaces;
public interface IFlashcardRepository
{
    Task<List<(FlashcardDeck Deck, int Count)>> ListAsync(Guid owner, CancellationToken token);
    Task<FlashcardDeck?> DeckAsync(Guid owner, Guid id, bool tracking, CancellationToken token);
    Task<Flashcard?> CardAsync(Guid owner, Guid id, CancellationToken token);
    Task<int> CountAsync(Guid owner, Guid deckId, CancellationToken token);
    Task<(List<Flashcard> Items, int Total)> PageAsync(Guid owner, Guid deckId, string query, int offset, int limit, CancellationToken token);
    Task<bool> DuplicateAsync(Guid owner, Guid deckId, string fingerprint, Guid except, CancellationToken token);
    void Add(FlashcardDeck deck);
    void Add(Flashcard card);
    void Remove(FlashcardDeck deck);
    void Remove(Flashcard card);
    Task SaveAsync(CancellationToken token);
}

public sealed class DataConflictException(string message) : Exception(message);
