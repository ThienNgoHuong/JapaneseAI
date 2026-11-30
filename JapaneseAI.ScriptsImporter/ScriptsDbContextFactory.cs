using JapaneseAI.DAL.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Npgsql;
namespace JapaneseAI.ScriptsImporter;

public sealed class ScriptsDbContextFactory : IDesignTimeDbContextFactory<ScriptsDbContext>
{
    public ScriptsDbContext CreateDbContext(string[] args)
    {
        var connection=new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("SCRIPTS_TEST_CONNECTION")
            ?? throw new InvalidOperationException("Missing SCRIPTS_TEST_CONNECTION."));
        if(connection.Database!="japanese_ai_test_db") throw new InvalidOperationException("Scripts migration/import only permits japanese_ai_test_db.");
        return new(new DbContextOptionsBuilder<ScriptsDbContext>().UseNpgsql(connection.ConnectionString,
            options=>options.MigrationsHistoryTable("__ScriptsMigrationsHistory")).Options);
    }
}
