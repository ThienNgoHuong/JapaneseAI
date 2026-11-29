using JapaneseAI.DAL.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Npgsql;

namespace JapaneseAI.GrammarImporter;

public sealed class GrammarDbContextFactory
    : IDesignTimeDbContextFactory<GrammarDbContext>
{
    public GrammarDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable(
            "GRAMMAR_TEST_CONNECTION");

        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException(
                "Missing GRAMMAR_TEST_CONNECTION.");

        var builder = new NpgsqlConnectionStringBuilder(connectionString);

        if (builder.Database != "japanese_ai_test_db")
            throw new InvalidOperationException(
                "Grammar importer currently allows japanese_ai_test_db only.");

        var options = new DbContextOptionsBuilder<GrammarDbContext>()
            .UseNpgsql(builder.ConnectionString, options => options.MigrationsHistoryTable("__GrammarMigrationsHistory"))
            .Options;

        return new GrammarDbContext(options);
    }
}