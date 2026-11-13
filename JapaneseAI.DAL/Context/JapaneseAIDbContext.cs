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

        public DbSet<Kanji> Kanjis => Set<Kanji>();
        public DbSet<KanjiReading> KanjiReadings => Set<KanjiReading>();
        public DbSet<KanjiMeaning> KanjiMeanings => Set<KanjiMeaning>();

        public DbSet<ExampleSentence> ExampleSentences => Set<ExampleSentence>();
        public DbSet<ExampleTranslation> ExampleTranslations => Set<ExampleTranslation>();
        public DbSet<ExampleSentenceIndex> ExampleSentenceIndices => Set<ExampleSentenceIndex>();
        public DbSet<AITranslationRecord> AITranslationRecords { get; set; }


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

            modelBuilder.Entity<Kanji>(entity =>
            {
                entity.HasKey(k => k.Id);

                entity.Property(k => k.Literal).HasMaxLength(4).IsRequired();

                entity.HasIndex(k => k.Literal).IsUnique();

                entity.HasMany(k => k.Readings)
                    .WithOne(r => r.Kanji)
                    .HasForeignKey(r => r.KanjiId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasMany(k => k.Meanings)
                    .WithOne(m => m.Kanji)
                    .HasForeignKey(m => m.KanjiId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<KanjiReading>(entity =>
            {
                entity.HasKey(r => r.Id);

                entity.Property(r => r.Type).HasMaxLength(20).IsRequired();

                entity.Property(r => r.Reading).HasMaxLength(100).IsRequired();

                entity.HasIndex(r => new { r.KanjiId, r.Type });
            });

            modelBuilder.Entity<KanjiMeaning>(entity =>
            {
                entity.HasKey(m => m.Id);

                entity.Property(m => m.Language).HasMaxLength(10).IsRequired();

                entity.Property(m => m.Meaning).HasMaxLength(500).IsRequired();

                entity.HasIndex(m => new { m.KanjiId, m.Language });
            });

            modelBuilder.Entity<ExampleSentence>(entity =>
            {
                entity.HasKey(x => x.Id);

                entity.HasIndex(x => x.TatoebaId).IsUnique();

                entity.Property(x => x.JapaneseText).IsRequired();

                entity.HasMany(x => x.Translations)
                    .WithOne(t => t.ExampleSentence)
                    .HasForeignKey(t => t.ExampleSentenceId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<ExampleTranslation>(entity =>
            {
                entity.HasKey(x => x.Id);

                entity.HasIndex(x => new
                {
                    x.ExampleSentenceId,
                    x.TatoebaId
                }).IsUnique();

                entity.Property(x => x.VietnameseText).IsRequired();
            });

            modelBuilder.Entity<ExampleSentenceIndex>(entity =>
            {
                entity.HasKey(e => e.Id);

                entity.Property(e => e.BaseForm)
                    .IsRequired();

                entity.Property(e => e.RawToken)
                    .IsRequired();

                entity.HasIndex(e => e.BaseForm);

                entity.HasIndex(e => e.ExampleSentenceId);

                entity.HasOne(e => e.ExampleSentence)
                    .WithMany(s => s.Indices)
                    .HasForeignKey(e => e.ExampleSentenceId)
                    .OnDelete(DeleteBehavior.Cascade);
            });


            modelBuilder.Entity<AITranslationRecord>(entity =>
            {
                entity.ToTable("AITranslationRecords");

                entity.HasKey(e => e.Id);

                entity.Property(e => e.Id)
                    .ValueGeneratedOnAdd();

                entity.Property(e => e.EntityType)
                    .HasMaxLength(50)
                    .IsRequired();

                entity.Property(e => e.EntityId)
                    .IsRequired();

                entity.Property(e => e.TargetLanguage)
                    .HasMaxLength(10)
                    .IsRequired();

                entity.Property(e => e.Provider)
                    .HasMaxLength(50)
                    .IsRequired();

                entity.Property(e => e.Model)
                    .HasMaxLength(100)
                    .IsRequired();

                entity.Property(e => e.Status)
                    .HasMaxLength(30)
                    .IsRequired();

                entity.Property(e => e.ReviewStatus)
                    .HasMaxLength(30)
                    .IsRequired();


                entity.Property(e => e.AIQualityStatus)
                    .HasMaxLength(30)
                    .HasDefaultValue("NotReviewed")
                    .IsRequired();

                entity.Property(e => e.AIReviewJson)
                    .HasColumnType("text");

                entity.Property(e => e.AIReviewedAt)
                    .HasColumnType("timestamp with time zone");

                entity.Property(e => e.AIReviewSourceHash)
                    .HasMaxLength(64);


                entity.Property(e => e.TranslationJson)
                    .HasColumnType("text");

                entity.Property(e => e.ErrorMessage)
                    .HasColumnType("text");

                entity.Property(e => e.AttemptCount)
                    .HasDefaultValue(0);

                entity.Property(e => e.CreatedAt)
                    .HasColumnType("timestamp with time zone")
                    .IsRequired();

                entity.Property(e => e.UpdatedAt)
                    .HasColumnType("timestamp with time zone")
                    .IsRequired();

                entity.Property(e => e.CompletedAt)
                    .HasColumnType("timestamp with time zone");

                // Mỗi đối tượng chỉ có một bản ghi theo dõi
                // cho mỗi ngôn ngữ đích.
                entity.HasIndex(e => new
                {
                    e.EntityType,
                    e.EntityId,
                    e.TargetLanguage
                }).IsUnique();
            });

        }
    }
}
