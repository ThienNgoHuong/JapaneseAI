using JapaneseAI.DAL.Context;
using Microsoft.EntityFrameworkCore;
try
{
    await using var db=new FlashcardsDbContextFactory().CreateDbContext([]);
    if(args.SequenceEqual(new[]{"--migrate"})){await db.Database.MigrateAsync();Console.WriteLine("Flashcards schema ready in japanese_ai_test_db.");}
    else if(args.SequenceEqual(new[]{"--check"})){Console.WriteLine("Pending Flashcards migrations: "+(await db.Database.GetPendingMigrationsAsync()).Count());}
    else{Console.WriteLine("Usage: --check | --migrate (test database only)");Environment.ExitCode=1;}
}
catch(Exception e){Console.Error.WriteLine(e is Npgsql.NpgsqlException?"Flashcards database operation failed.":e.Message);Environment.ExitCode=1;}
