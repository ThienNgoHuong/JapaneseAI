using JapaneseAI.DAL.Entities;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.DAL.Context;

public sealed class GrammarDbContext(DbContextOptions<GrammarDbContext> options) : DbContext(options)
{
    public DbSet<GrammarPoint> GrammarPoints => Set<GrammarPoint>();
    public DbSet<GrammarExample> GrammarExamples => Set<GrammarExample>();
    public DbSet<GrammarImportRun> GrammarImportRuns => Set<GrammarImportRun>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
            modelBuilder.Entity<GrammarPoint>(entity =>
            {
                entity.ToTable("GrammarPoints");

                entity.HasKey(x => x.Id);

                entity.Property(x => x.Title)
                    .IsRequired()
                    .HasMaxLength(500);

                entity.Property(x => x.ShortExplanation)
                    .IsRequired()
                    .HasColumnType("text");

                entity.Property(x => x.LongExplanation)
                    .IsRequired()
                    .HasColumnType("text");

                entity.Property(x => x.Formation)
                    .IsRequired()
                    .HasColumnType("text");

                entity.Property(x => x.Language)
                    .IsRequired()
                    .HasMaxLength(10);

                entity.Property(x => x.SourceName)
                    .IsRequired()
                    .HasMaxLength(50);

                entity.Property(x => x.SourceKey)
                    .IsRequired()
                    .HasMaxLength(200);

                entity.Property(x => x.SourceRevision)
                    .IsRequired()
                    .HasMaxLength(64);

                entity.Property(x => x.SourceUrl)
                    .IsRequired()
                    .HasMaxLength(1000);

                entity.HasIndex(x => x.SourceKey).IsUnique();

                entity.HasIndex(x => new
                {
                    x.JlptLevel,
                    x.SortOrder
                });
            });

            modelBuilder.Entity<GrammarExample>(entity =>
            {
                entity.ToTable("GrammarExamples");

                entity.HasKey(x => x.Id);

                entity.Property(x => x.Japanese)
                    .IsRequired()
                    .HasColumnType("text");

                entity.Property(x => x.Romaji)
                    .IsRequired()
                    .HasColumnType("text");

                entity.Property(x => x.EnglishTranslation)
                    .IsRequired()
                    .HasColumnType("text");

                entity.HasOne(x => x.GrammarPoint)
                    .WithMany(x => x.Examples)
                    .HasForeignKey(x => x.GrammarPointId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasIndex(x => new
                {
                    x.GrammarPointId,
                    x.SortOrder
                }).IsUnique();
            });

        modelBuilder.Entity<GrammarPoint>().ToTable(t => t.HasCheckConstraint("CK_GrammarPoints_JlptLevel", "\"JlptLevel\" BETWEEN 1 AND 5"));
        modelBuilder.Entity<GrammarImportRun>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.SourceName).HasMaxLength(50);
            entity.Property(x => x.SourceRevision).HasMaxLength(64);
            entity.Property(x => x.Status).HasMaxLength(30);
            entity.HasIndex(x => x.SourceRevision);
        });
    }
}
