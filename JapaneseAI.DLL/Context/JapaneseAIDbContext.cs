using JapaneseAI.DLL.Entities;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.DLL.Context
{
    public class JapaneseAIDbContext : DbContext
    {
        public JapaneseAIDbContext(DbContextOptions<JapaneseAIDbContext> options) : base(options)
        {
        }
        public DbSet<Vocabulary> Vocabularies => Set<Vocabulary>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Vocabulary>(entity =>
            {
                entity.HasKey(x => x.id);
                entity.Property(x => x.Word).IsRequired().HasMaxLength(200);
                entity.Property(x => x.Reading).IsRequired().HasMaxLength(200);
                entity.Property(x => x.Meaning).IsRequired().HasMaxLength(1000);
                entity.Property(x => x.JlptLevel).HasMaxLength(2);
            });
        }
    }
}
