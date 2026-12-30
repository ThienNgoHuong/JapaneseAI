namespace JapaneseAI.BLL.DTOs.Flashcards;
public sealed record FlashcardDeckInput(string Name, string? Description, Guid? Version = null);
public sealed record FlashcardInput(
    Guid DeckId,
    string Front,
    string Back,
    string? Reading = null,
    string? Example = null,
    string? Notes = null,
    string SourceKind = "manual",
    string? SourceId = null,
    string? SourceLabel = null,
    Guid? Version = null);
public sealed record FlashcardDeckDto(Guid Id, string Name, string Description, int CardCount, DateTimeOffset UpdatedAt, Guid Version);
public sealed record FlashcardDto(
    Guid Id,
    Guid DeckId,
    string Front,
    string Back,
    string Reading,
    string Example,
    string Notes,
    string SourceKind,
    string? SourceId,
    string SourceLabel,
    Guid Version);
public sealed record FlashcardPage(FlashcardDeckDto Deck, List<FlashcardDto> Items, int Total, int Offset, bool HasMore);
