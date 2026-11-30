using JapaneseAI.DAL.Entities;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.DAL.Context;

public sealed class ReadingDbContext(DbContextOptions<ReadingDbContext> options) : DbContext(options)
{
    public DbSet<ReadingSource> ReadingSources => Set<ReadingSource>();
    public DbSet<ReadingArticle> ReadingArticles => Set<ReadingArticle>();
    public DbSet<ReadingSection> ReadingSections => Set<ReadingSection>();
    public DbSet<ReadingMedia> ReadingMedia => Set<ReadingMedia>();
    public DbSet<ReadingImportRun> ReadingImportRuns => Set<ReadingImportRun>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<ReadingSource>(e => {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Key).IsUnique();
            e.Property(x => x.Key).HasMaxLength(40);
        });
        model.Entity<ReadingArticle>(e => {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.ReadingSourceId, x.SourceKey }).IsUnique();
            e.HasIndex(x => new { x.ReadingSourceId, x.Id });
            e.Property(x => x.SourceKey).HasMaxLength(500);
            e.Property(x => x.Title).HasMaxLength(1000);
            e.Property(x => x.ContentHash).HasMaxLength(64);
            e.HasOne(x => x.Source).WithMany().HasForeignKey(x => x.ReadingSourceId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Sections).WithOne().HasForeignKey(x => x.ReadingArticleId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Media).WithOne().HasForeignKey(x => x.ReadingArticleId).OnDelete(DeleteBehavior.Cascade);
        });
        model.Entity<ReadingSection>(e => {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.ReadingArticleId, x.SortOrder }).IsUnique();
            e.Property(x => x.BlocksJson).HasColumnType("jsonb");
        });
        model.Entity<ReadingMedia>(e => {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.ReadingArticleId, x.Key }).IsUnique();
            e.Property(x => x.Key).HasMaxLength(64);
            e.Property(x => x.StorageKey).HasMaxLength(250);
            e.Property(x => x.ThumbnailKey).HasMaxLength(250);
            e.Property(x => x.Hash).HasMaxLength(64);
        });
        model.Entity<ReadingImportRun>(e => {
            e.HasKey(x => x.Id);
            e.Property(x => x.ManifestJson).HasColumnType("jsonb");
        });
    }
}
