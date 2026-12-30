using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

try
{
    var mainGrant = args.Length == 3 && args[0] == "--grant-admin" && args[2] == "--main";
    var connection = Environment.GetEnvironmentVariable("JAPANESEAI_ADMIN_CONNECTION");
    if (mainGrant && (string.IsNullOrEmpty(connection) || new Npgsql.NpgsqlConnectionStringBuilder(connection).Database != "japanese_ai_db"))
        throw new InvalidOperationException("Explicit main admin connection required.");
    await using var db = mainGrant ? new JapaneseAIDbContext(new DbContextOptionsBuilder<JapaneseAIDbContext>().UseNpgsql(connection!, x => x.MigrationsHistoryTable("__JapaneseAIMigrationsHistory")).Options) : new JapaneseAIDbContextFactory().CreateDbContext([]);
    var services = new ServiceCollection();
    services.AddLogging(o => o.SetMinimumLevel(LogLevel.Error));
    services.AddSingleton(db);
    services.AddIdentityCore<ApplicationUser>().AddRoles<IdentityRole<Guid>>().AddEntityFrameworkStores<JapaneseAIDbContext>();
    await using var provider = services.BuildServiceProvider();
    if (args.SequenceEqual(new[] { "--migrate" }))
    {
        await db.Database.MigrateAsync();
        var roles = provider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        foreach (var role in new[]
        {
            "User",
            "Admin"
        }

        )
            if (!await roles.RoleExistsAsync(role))
            {
                var result = await roles.CreateAsync(new(role));
                if (!result.Succeeded)
                    throw new InvalidOperationException("Cannot create roles.");
            }

        Console.WriteLine("Auth schema and roles ready in japanese_ai_test_db.");
    }
    else if ((args.Length == 2 || mainGrant) && args[0] == "--grant-admin")
    {
        var users = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.FindByEmailAsync(args[1]) ?? throw new InvalidOperationException("Account not found.");
        if (!user.EmailConfirmed)
            throw new InvalidOperationException("Confirm the account email first.");
        var result = await users.AddToRoleAsync(user, "Admin");
        if (!result.Succeeded)
            throw new InvalidOperationException("Role assignment failed.");
        await users.UpdateSecurityStampAsync(user);
        Console.WriteLine("Admin granted. Sign in again to update the session.");
    }
    else if (args.SequenceEqual(new[] { "--check" }))
        Console.WriteLine("Pending Auth migrations: " + (await db.Database.GetPendingMigrationsAsync()).Count());
    else
    {
        Console.WriteLine("Usage: --check | --migrate | --grant-admin email [--main] (main role grants explicit; migrations/checks test-only)");
        Environment.ExitCode = 1;
    }
}
catch (Exception e)
{
    Console.Error.WriteLine(e is Npgsql.NpgsqlException ? "Auth database operation failed." : e.Message);
    Environment.ExitCode = 1;
}
