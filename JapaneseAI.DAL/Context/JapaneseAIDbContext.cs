using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.DAL.Context
{
    public class JapaneseAIDbContext : DbContext
    {
        public JapaneseAIDbContext(DbContextOptions<JapaneseAIDbContext> options) : base(options)
        {
        }
        public DbSet<Vocabulary> Vocabularies => Set<Vocabulary>();
        public DbSet<VocabularyReading> VocabularyReadings => Set<VocabularyReading>();
        public DbSet<VocabularySense> VocabularySenses => Set<VocabularySense>();
        public DbSet<VocabularyKanjiForm> VocabularyKanjiForms => Set<VocabularyKanjiForm>();
        public DbSet<VocabularyGloss> VocabularyGlosses => Set<VocabularyGloss>();


        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Vocabulary>(entity =>
            {
                entity.HasKey(x => x.Id);
                entity.Property(x => x.Word).IsRequired().HasMaxLength(200);
                entity.Property(x => x.Reading).IsRequired().HasMaxLength(200);
                entity.Property(x => x.Meaning).IsRequired().HasMaxLength(1000);
                entity.Property(x => x.JlptLevel).HasMaxLength(2);
                entity.HasIndex(x => x.JmdictEntryId).IsUnique();
            });

            modelBuilder.Entity<VocabularyReading>(entity =>
            {
                entity.HasKey(x => x.Id);
                entity.Property(x => x.Reading).IsRequired().HasMaxLength(200);
                entity.HasOne(x => x.Vocabulary).WithMany(x => x.Readings).HasForeignKey(x => x.VocabularyId);
            });

            modelBuilder.Entity<VocabularySense>(entity =>
            {
                entity.HasKey(x => x.Id);
                entity.Property(x => x.Meaning).IsRequired().HasMaxLength(1000);
                entity.Property(x => x.Language).HasMaxLength(10);
                entity.HasOne(x => x.Vocabulary).WithMany(x => x.Senses).HasForeignKey(x => x.VocabularyId);
            });

            modelBuilder.Entity<VocabularyKanjiForm>(entity =>
            {
                entity.HasKey(x => x.Id);
                entity.Property(x => x.Text).IsRequired().HasMaxLength(200);
                entity.HasIndex(x => new
                {
                    x.VocabularyId,
                    x.SortOrder
                });
                entity.HasOne(x => x.Vocabulary).WithMany(x => x.KanjiForms).HasForeignKey(x => x.VocabularyId);
            });

            modelBuilder.Entity<VocabularyGloss>(entity =>
            {
                entity.HasKey(x => x.Id);
                entity.Property(x => x.Language).IsRequired().HasMaxLength(10);
                entity.Property(x => x.Meaning).IsRequired().HasMaxLength(1000);
                entity.HasIndex(x => new
                {
                    x.VocabularySenseId,
                    x.Language
                });
                entity.HasOne(x => x.VocabularySense).WithMany(x => x.Glosses).HasForeignKey(x => x.VocabularySenseId);
            });
        }
    }
}
