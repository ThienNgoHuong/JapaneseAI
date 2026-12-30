using JapaneseAI.DAL.Context;
using JapaneseAI.GrammarImporter;
using Microsoft.EntityFrameworkCore;

try
{
    var apply = args.Contains("--apply", StringComparer.Ordinal);
    var source = args.Length > 0 && !args[0].StartsWith("--", StringComparison.Ordinal) ? args[0] : Path.Combine("data", "hanabira", "grammar");
    if (args.Any(a => a.StartsWith("--", StringComparison.Ordinal) && a != "--apply"))
        throw new ArgumentException("Use: GrammarImporter [source-directory] [--apply]. Default is dry-run.");
    var snapshot = await GrammarImportService.ReadAsync(source);
    foreach (var file in snapshot.Files)
    {
        var duplicates = file.Records.GroupBy(r => r.Title.Trim()).Where(g => g.Count() > 1).ToArray();
        Console.WriteLine($"N{file.Level}: {file.Records.Length} points; examples={file.Records.Sum(r => r.Examples.Length)}; duplicate title groups={duplicates.Length}");
    }

    Console.WriteLine($"Snapshot {snapshot.Revision}; total={snapshot.PointCount}; examples={snapshot.ExampleCount}");
    if (!apply)
    {
        Console.WriteLine("DRY RUN: no database connection or writes.");
        return;
    }

    await using var db = new JapaneseAIDbContextFactory().CreateDbContext([]);
    await db.Database.OpenConnectionAsync();
    using (var check = db.Database.GetDbConnection().CreateCommand())
    {
        check.CommandText = "SELECT current_database()";
        if (!Equals(await check.ExecuteScalarAsync(), "japanese_ai_test_db"))
            throw new InvalidOperationException("Runtime target is not the test database.");
    }

    var result = await GrammarImportService.ImportAsync(db, snapshot);
    Console.WriteLine($"TEST DATABASE: inserted={result.Inserted}; skipped={result.Skipped}; examples inserted={result.Examples}");
}
catch (Exception exception)
{
    Console.Error.WriteLine($"Grammar importer: {exception.GetType().Name}: {exception.Message}");
    Environment.ExitCode = 1;
}
