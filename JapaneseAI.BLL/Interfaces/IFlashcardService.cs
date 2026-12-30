using JapaneseAI.BLL.DTOs.Flashcards;

namespace JapaneseAI.BLL.Interfaces;
public interface IFlashcardService
{
    Task<List<FlashcardDeckDto>> ListAsync(Guid owner, CancellationToken token);
    Task<FlashcardDeckDto> SaveDeckAsync(Guid owner, Guid? id, FlashcardDeckInput input, CancellationToken token);
    Task DeleteDeckAsync(Guid owner, Guid id, Guid version, CancellationToken token);
    Task<FlashcardPage> PageAsync(Guid owner, Guid deckId, string? q, int offset, int limit, CancellationToken token);
    Task<FlashcardDto> SaveCardAsync(Guid owner, Guid? id, FlashcardInput input, CancellationToken token);
    Task DeleteCardAsync(Guid owner, Guid id, Guid version, CancellationToken token);
}
