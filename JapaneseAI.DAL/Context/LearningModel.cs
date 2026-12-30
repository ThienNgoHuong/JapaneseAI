using JapaneseAI.DAL.Entities;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.DAL.Context;
public static class LearningModel
{
    public static void ConfigureLearning(this ModelBuilder model)
    {
        model.Entity<WritingAttempt>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.OwnerId, x.OperationId }).IsUnique();
            e.HasIndex(x => new { x.OwnerId, x.Script, x.CompletedAt });
            e.Property(x => x.Script).HasMaxLength(10);
            e.Property(x => x.Symbol).HasMaxLength(8);
            e.Property(x => x.Mode).HasMaxLength(10);
        });
        model.Entity<LearningSettings>(e =>
        {
            e.HasKey(x => x.OwnerId);
            e.Property(x => x.TimeZone).HasMaxLength(100);
            e.Property(x => x.Version).IsConcurrencyToken();
        });
        model.Entity<NotebookEntry>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.OwnerId, x.Key }).IsUnique();
            e.HasIndex(x => new { x.OwnerId, x.UpdatedAt });
            e.Property(x => x.Key).HasMaxLength(100);
            e.Property(x => x.Kind).HasMaxLength(20);
            e.Property(x => x.Status).HasMaxLength(20);
            e.Property(x => x.Word).HasMaxLength(500);
            e.Property(x => x.Version).IsConcurrencyToken();
        });
        model.Entity<PersonalReading>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.OwnerId, x.ArticleId }).IsUnique();
            e.HasIndex(x => new { x.OwnerId, x.UpdatedAt });
            e.Property(x => x.Version).IsConcurrencyToken();
        });
        model.Entity<SrsState>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.OwnerId, x.CardId }).IsUnique();
            e.HasIndex(x => new { x.OwnerId, x.Paused, x.DueAt });
            e.Property(x => x.Version).IsConcurrencyToken();
        });
        // Audit tables intentionally retain snapshots when a source card/article is deleted.
        model.Entity<SrsReview>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.OwnerId, x.LocalDate });
        });
        model.Entity<QuizSession>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.OwnerId, x.CreatedAt });
            e.Property(x => x.QuestionsJson).HasColumnType("jsonb");
            e.Property(x => x.Version).IsConcurrencyToken();
        });
        model.Entity<StudyActivity>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.OwnerId, x.Key }).IsUnique();
            e.HasIndex(x => new { x.OwnerId, x.LocalDate });
            e.Property(x => x.Key).HasMaxLength(120);
        });
    }
}
