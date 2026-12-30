using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Npgsql;

namespace JapaneseAI.DAL.Context;
public sealed class JapaneseAIDbContextFactory : IDesignTimeDbContextFactory<JapaneseAIDbContext>
{
    public JapaneseAIDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("JAPANESEAI_TEST_CONNECTION") ?? throw new InvalidOperationException("Set JAPANESEAI_TEST_CONNECTION for local setup/tests.");
        if (new NpgsqlConnectionStringBuilder(connection).Database != "japanese_ai_test_db")
            throw new InvalidOperationException("Setup/tests permit japanese_ai_test_db only.");
        return new(new DbContextOptionsBuilder<JapaneseAIDbContext>().UseNpgsql(connection, x => x.MigrationsHistoryTable("__JapaneseAIMigrationsHistory")).Options);
    }
}
