using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
﻿using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.DAL.Context
{
    public class JapaneseAIDbContext : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>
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


    public DbSet<GrammarPoint> GrammarPoints => Set<GrammarPoint>();
    public DbSet<GrammarExample> GrammarExamples => Set<GrammarExample>();
    public DbSet<GrammarImportRun> GrammarImportRuns => Set<GrammarImportRun>();
    public DbSet<ReadingSource> ReadingSources => Set<ReadingSource>();
    public DbSet<ReadingArticle> ReadingArticles => Set<ReadingArticle>();
    public DbSet<ReadingSection> ReadingSections => Set<ReadingSection>();
    public DbSet<ReadingMedia> ReadingMedia => Set<ReadingMedia>();
    public DbSet<ReadingImportRun> ReadingImportRuns => Set<ReadingImportRun>();
    public DbSet<ScriptAudio> ScriptAudios => Set<ScriptAudio>();
    public DbSet<KanaCharacter> KanaCharacters => Set<KanaCharacter>();
    public DbSet<ScriptImportRun> ScriptImportRuns => Set<ScriptImportRun>();
    public DbSet<FlashcardDeck> FlashcardDecks => Set<FlashcardDeck>();
    public DbSet<Flashcard> Flashcards => Set<Flashcard>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.ConfigureLearning();
            modelBuilder.ConfigureDokkai();
            modelBuilder.Entity<ApplicationUser>().ToTable("AspNetUsers","auth");
            modelBuilder.Entity<IdentityRole<Guid>>().ToTable("AspNetRoles","auth");
            modelBuilder.Entity<IdentityUserClaim<Guid>>().ToTable("AspNetUserClaims","auth");
            modelBuilder.Entity<IdentityUserLogin<Guid>>().ToTable("AspNetUserLogins","auth");
            modelBuilder.Entity<IdentityUserToken<Guid>>().ToTable("AspNetUserTokens","auth");
            modelBuilder.Entity<IdentityUserRole<Guid>>().ToTable("AspNetUserRoles","auth");
            modelBuilder.Entity<IdentityRoleClaim<Guid>>().ToTable("AspNetRoleClaims","auth");
            modelBuilder.Entity<ApplicationUser>().Property(x=>x.DisplayName).HasMaxLength(80);
            modelBuilder.Entity<ApplicationUser>().HasIndex(x=>x.NormalizedEmail).IsUnique().HasDatabaseName("UniqueEmail");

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


        modelBuilder.Entity<ReadingSource>(e => {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Key).IsUnique();
            e.Property(x => x.Key).HasMaxLength(40);
        });
        modelBuilder.Entity<ReadingArticle>(e => {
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
        modelBuilder.Entity<ReadingSection>(e => {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.ReadingArticleId, x.SortOrder }).IsUnique();
            e.Property(x => x.BlocksJson).HasColumnType("jsonb");
        });
        modelBuilder.Entity<ReadingMedia>(e => {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.ReadingArticleId, x.Key }).IsUnique();
            e.Property(x => x.Key).HasMaxLength(64);
            e.Property(x => x.StorageKey).HasMaxLength(250);
            e.Property(x => x.ThumbnailKey).HasMaxLength(250);
            e.Property(x => x.Hash).HasMaxLength(64);
        });
        modelBuilder.Entity<ReadingImportRun>(e => {
            e.HasKey(x => x.Id);
            e.Property(x => x.ManifestJson).HasColumnType("jsonb");
        });


        modelBuilder.Entity<ScriptAudio>(e => {
            e.HasKey(x => x.Id); e.HasIndex(x => x.Key).IsUnique();
            e.Property(x => x.Key).HasMaxLength(20);
            e.Property(x => x.OriginalKey).HasMaxLength(150); e.Property(x => x.PlaybackKey).HasMaxLength(150);
            e.Property(x => x.OriginalHash).HasMaxLength(64); e.Property(x => x.PlaybackHash).HasMaxLength(64);
        });
        modelBuilder.Entity<KanaCharacter>(e => {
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
        modelBuilder.Entity<ScriptImportRun>().HasKey(x => x.Id);


        modelBuilder.Entity<FlashcardDeck>(e => {
            e.HasKey(x=>x.Id); e.HasIndex(x=>new{x.OwnerId,x.UpdatedAt});
            e.Property(x=>x.Name).HasMaxLength(120);e.Property(x=>x.Description).HasMaxLength(600);
            e.Property(x=>x.Version).IsConcurrencyToken();
        });
        modelBuilder.Entity<Flashcard>(e=>{
            e.HasKey(x=>x.Id);e.HasIndex(x=>new{x.DeckId,x.Fingerprint}).IsUnique();
            e.HasIndex(x=>new{x.DeckId,x.CreatedAt,x.Id});
            e.Property(x=>x.Front).HasMaxLength(500);e.Property(x=>x.Back).HasMaxLength(8000);
            e.Property(x=>x.Reading).HasMaxLength(500);e.Property(x=>x.Example).HasMaxLength(4000);e.Property(x=>x.Notes).HasMaxLength(4000);
            e.Property(x=>x.SourceKind).HasMaxLength(20);e.Property(x=>x.SourceId).HasMaxLength(20);
            e.Property(x=>x.SourceLabel).HasMaxLength(200);e.Property(x=>x.Fingerprint).HasMaxLength(64);
            e.Property(x=>x.Version).IsConcurrencyToken();
            e.HasOne(x=>x.Deck).WithMany(x=>x.Cards).HasForeignKey(x=>x.DeckId).OnDelete(DeleteBehavior.Cascade);
        });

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

                entity.Property(x => x.Text).IsRequired();
                entity.Property(x => x.Language).HasMaxLength(3).HasDefaultValue("vie").IsRequired();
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
                entity.Property<string>("HumanReviewJson").HasColumnType("text").IsRequired(false);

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
