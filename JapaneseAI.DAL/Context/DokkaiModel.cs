using JapaneseAI.DAL.Entities;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.DAL.Context;
public static class DokkaiModel
{
    public static void ConfigureDokkai(this ModelBuilder b)
    {
        b.Entity<DokkaiSettings>().ToTable("DokkaiSettings");
        b.Entity<DokkaiSettings>().Property(x => x.Version).IsConcurrencyToken();
        b.Entity<DokkaiJob>().ToTable("DokkaiJobs");
        b.Entity<DokkaiJob>().HasIndex(x => new { x.OwnerId, x.OperationId }).IsUnique();
        b.Entity<DokkaiJob>().HasIndex(x => new { x.Status, x.NextAt });
        b.Entity<DokkaiJob>().HasIndex(x => new { x.OwnerId, x.QuotaDate });
        b.Entity<DokkaiArticle>().ToTable("DokkaiArticles");
        b.Entity<DokkaiArticle>().Property(x => x.ContentJson).HasColumnType("jsonb");
        b.Entity<DokkaiArticle>().HasIndex(x => new { x.Level, x.Kind, x.Hidden });
        b.Entity<DokkaiAttempt>().ToTable("DokkaiAttempts");
        b.Entity<DokkaiAttempt>().HasIndex(x => new { x.OwnerId, x.ArticleId });
        b.Entity<DokkaiAttempt>().Property(x => x.Version).IsConcurrencyToken();
        b.Entity<DokkaiAttempt>().Property(x => x.AnswersJson).HasColumnType("jsonb");
        b.Entity<DokkaiAttempt>().HasOne<DokkaiArticle>().WithMany().HasForeignKey(x => x.ArticleId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<DokkaiReport>().ToTable("DokkaiReports");
        b.Entity<DokkaiReport>().HasIndex(x => new { x.OwnerId, x.ArticleId, x.Question, x.Status });
        b.Entity<DokkaiReport>().HasOne<DokkaiArticle>().WithMany().HasForeignKey(x => x.ArticleId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<DokkaiUsage>().ToTable("DokkaiUsage");
        b.Entity<DokkaiUsage>().HasIndex(x => x.CreatedAt);
        b.Entity<DokkaiSettingAudit>().ToTable("DokkaiSettingAudits");
        b.Entity<AiUsageEntry>(e =>
        {
            e.ToTable("AiUsageEntries");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.CreatedAt, x.Id });
            e.HasIndex(x => new { x.Feature, x.CreatedAt });
            e.HasIndex(x => new { x.RequestId, x.Attempt }).IsUnique();
            e.Property(x => x.CostUsd).HasPrecision(20, 10);
            e.Property(x => x.Feature).HasMaxLength(64);
            e.Property(x => x.Provider).HasMaxLength(64);
            e.Property(x => x.Model).HasMaxLength(200);
            e.Property(x => x.ProviderRequestId).HasMaxLength(200);
            e.Property(x => x.Status).HasMaxLength(40);
            e.Property(x => x.ErrorCode).HasMaxLength(80);
            e.Property(x => x.CostSource).HasMaxLength(32);
        });
    }
}
