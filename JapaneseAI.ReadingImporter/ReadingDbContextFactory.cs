using JapaneseAI.DAL.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Npgsql;

namespace JapaneseAI.ReadingImporter;

public sealed class ReadingDbContextFactory : IDesignTimeDbContextFactory<ReadingDbContext>
{
    public ReadingDbContext CreateDbContext(string[] args)
    {
        var connection = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("READING_TEST_CONNECTION")
            ?? throw new InvalidOperationException("Missing READING_TEST_CONNECTION."));
        if (connection.Database != "japanese_ai_test_db")
            throw new InvalidOperationException("Reading migration/import only allows japanese_ai_test_db.");
        return new(new DbContextOptionsBuilder<ReadingDbContext>().UseNpgsql(connection.ConnectionString,
            o => o.MigrationsHistoryTable("__ReadingMigrationsHistory")).Options);
    }
}
