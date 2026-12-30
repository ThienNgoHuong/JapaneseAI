using JapaneseAI.DAL.Entities;

namespace JapaneseAI.DAL.Repositories.Interfaces;
public interface ISrsRepository
{
    Task<List<Flashcard>> CardsAsync(Guid owner, Guid? deck, CancellationToken ct);
    Task<Flashcard?> CardForUpdateAsync(Guid owner, Guid card, CancellationToken ct);
    Task<List<SrsState>> StatesAsync(Guid owner, CancellationToken ct);
    Task<SrsState?> StateAsync(Guid owner, Guid card, CancellationToken ct);
    Task<int> NewCountAsync(Guid owner, DateOnly date, CancellationToken ct);
    Task<SrsReview?> ReviewAsync(Guid owner, Guid operation, CancellationToken ct);
    void Add(SrsState state);
    void Add(SrsReview review);
}
