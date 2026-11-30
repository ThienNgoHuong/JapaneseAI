using JapaneseAI.DAL.Entities;
using Microsoft.EntityFrameworkCore;
namespace JapaneseAI.DAL.Context;

public sealed class ScriptsDbContext(DbContextOptions<ScriptsDbContext> options) : DbContext(options)
{
    public DbSet<ScriptAudio> ScriptAudios => Set<ScriptAudio>();
    public DbSet<KanaCharacter> KanaCharacters => Set<KanaCharacter>();
    public DbSet<ScriptImportRun> ScriptImportRuns => Set<ScriptImportRun>();
    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<ScriptAudio>(e => {
            e.HasKey(x => x.Id); e.HasIndex(x => x.Key).IsUnique();
            e.Property(x => x.Key).HasMaxLength(20);
            e.Property(x => x.OriginalKey).HasMaxLength(150); e.Property(x => x.PlaybackKey).HasMaxLength(150);
            e.Property(x => x.OriginalHash).HasMaxLength(64); e.Property(x => x.PlaybackHash).HasMaxLength(64);
        });
        model.Entity<KanaCharacter>(e => {
            e.HasKey(x => x.Id); e.HasIndex(x => new { x.Script, x.Symbol }).IsUnique();
            e.HasIndex(x => new { x.Script, x.Group, x.SortOrder });
            e.Property(x => x.Script).HasMaxLength(20); e.Property(x => x.Symbol).HasMaxLength(8);
            e.Property(x => x.SoundKey).HasMaxLength(20); e.Property(x => x.Group).HasMaxLength(20);
            e.HasOne(x => x.Audio).WithMany().HasForeignKey(x => x.AudioId).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t => {
                t.HasCheckConstraint("CK_KanaCharacters_Script", "\"Script\" IN ('hiragana','katakana')");
                t.HasCheckConstraint("CK_KanaCharacters_Column", "\"Column\" BETWEEN 0 AND 4");
            });
        });
        model.Entity<ScriptImportRun>().HasKey(x => x.Id);
    }
}
