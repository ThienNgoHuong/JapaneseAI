namespace JapaneseAI.DAL.Entities;
public sealed class FlashcardDeck
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerId
    {
        get; set;
    }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public Guid Version { get; set; } = Guid.NewGuid();
    public ICollection<Flashcard> Cards { get; set; } = [];
}

public sealed class Flashcard
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DeckId
    {
        get; set;
    }
    public FlashcardDeck Deck { get; set; } = null!;
    public string Front { get; set; } = "";
    public string Back { get; set; } = "";
    public string Reading { get; set; } = "";
    public string Example { get; set; } = "";
    public string Notes { get; set; } = "";
    public string SourceKind { get; set; } = "manual";
    public string? SourceId
    {
        get; set;
    }
    public string SourceLabel { get; set; } = "";
    public string Fingerprint { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public Guid Version { get; set; } = Guid.NewGuid();
}
