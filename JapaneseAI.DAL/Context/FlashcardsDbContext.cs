using JapaneseAI.DAL.Entities;
using Microsoft.EntityFrameworkCore;
namespace JapaneseAI.DAL.Context;

public sealed class FlashcardsDbContext(DbContextOptions<FlashcardsDbContext> options) : DbContext(options)
{
    public DbSet<FlashcardDeck> FlashcardDecks => Set<FlashcardDeck>();
    public DbSet<Flashcard> Flashcards => Set<Flashcard>();
    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<FlashcardDeck>(e => {
            e.HasKey(x=>x.Id); e.HasIndex(x=>new{x.OwnerId,x.UpdatedAt});
            e.Property(x=>x.Name).HasMaxLength(120);e.Property(x=>x.Description).HasMaxLength(600);
            e.Property(x=>x.Version).IsConcurrencyToken();
        });
        model.Entity<Flashcard>(e=>{
            e.HasKey(x=>x.Id);e.HasIndex(x=>new{x.DeckId,x.Fingerprint}).IsUnique();
            e.HasIndex(x=>new{x.DeckId,x.CreatedAt,x.Id});
            e.Property(x=>x.Front).HasMaxLength(500);e.Property(x=>x.Back).HasMaxLength(8000);
            e.Property(x=>x.Reading).HasMaxLength(500);e.Property(x=>x.Example).HasMaxLength(4000);e.Property(x=>x.Notes).HasMaxLength(4000);
            e.Property(x=>x.SourceKind).HasMaxLength(20);e.Property(x=>x.SourceId).HasMaxLength(20);
            e.Property(x=>x.SourceLabel).HasMaxLength(200);e.Property(x=>x.Fingerprint).HasMaxLength(64);
            e.Property(x=>x.Version).IsConcurrencyToken();
            e.HasOne(x=>x.Deck).WithMany(x=>x.Cards).HasForeignKey(x=>x.DeckId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
