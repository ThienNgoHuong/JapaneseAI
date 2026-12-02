using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Npgsql;
namespace JapaneseAI.DAL.Context;

public sealed class FlashcardsDbContextFactory : IDesignTimeDbContextFactory<FlashcardsDbContext>
{
    public FlashcardsDbContext CreateDbContext(string[] args)
    {
        var connection=new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("FLASHCARDS_TEST_CONNECTION")
            ?? throw new InvalidOperationException("Set FLASHCARDS_TEST_CONNECTION."));
        if(connection.Database!="japanese_ai_test_db")throw new InvalidOperationException("Flashcard migrations require japanese_ai_test_db.");
        return new(new DbContextOptionsBuilder<FlashcardsDbContext>().UseNpgsql(connection.ConnectionString,
            x=>x.MigrationsHistoryTable("__FlashcardsMigrationsHistory")).Options);
    }
}
