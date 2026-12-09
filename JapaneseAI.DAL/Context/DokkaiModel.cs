using JapaneseAI.DAL.Entities;
using Microsoft.EntityFrameworkCore;
namespace JapaneseAI.DAL.Context;
public static class DokkaiModel {
 public static void ConfigureDokkai(this ModelBuilder b){
 b.Entity<DokkaiSettings>().ToTable("DokkaiSettings");b.Entity<DokkaiSettings>().Property(x=>x.Version).IsConcurrencyToken();
 b.Entity<DokkaiJob>().ToTable("DokkaiJobs");b.Entity<DokkaiJob>().HasIndex(x=>new{x.OwnerId,x.OperationId}).IsUnique();
 b.Entity<DokkaiJob>().HasIndex(x=>new{x.Status,x.NextAt});b.Entity<DokkaiJob>().HasIndex(x=>new{x.OwnerId,x.QuotaDate});
 b.Entity<DokkaiArticle>().ToTable("DokkaiArticles");b.Entity<DokkaiArticle>().Property(x=>x.ContentJson).HasColumnType("jsonb");
 b.Entity<DokkaiArticle>().HasIndex(x=>new{x.Level,x.Kind,x.Hidden});
 b.Entity<DokkaiAttempt>().ToTable("DokkaiAttempts");b.Entity<DokkaiAttempt>().HasIndex(x=>new{x.OwnerId,x.ArticleId});
 b.Entity<DokkaiAttempt>().Property(x=>x.Version).IsConcurrencyToken();b.Entity<DokkaiAttempt>().Property(x=>x.AnswersJson).HasColumnType("jsonb");
 b.Entity<DokkaiAttempt>().HasOne<DokkaiArticle>().WithMany().HasForeignKey(x=>x.ArticleId).OnDelete(DeleteBehavior.Restrict);
 b.Entity<DokkaiReport>().ToTable("DokkaiReports");b.Entity<DokkaiReport>().HasIndex(x=>new{x.OwnerId,x.ArticleId,x.Question,x.Status});
 b.Entity<DokkaiReport>().HasOne<DokkaiArticle>().WithMany().HasForeignKey(x=>x.ArticleId).OnDelete(DeleteBehavior.Restrict);
 b.Entity<DokkaiUsage>().ToTable("DokkaiUsage");b.Entity<DokkaiUsage>().HasIndex(x=>x.CreatedAt);
 b.Entity<DokkaiSettingAudit>().ToTable("DokkaiSettingAudits");
 }
}
