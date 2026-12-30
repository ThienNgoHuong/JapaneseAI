using JapaneseAI.DAL.Context;
using JapaneseAI.ReadingImporter;

try
{
    if (args.Any(a => a.StartsWith("--") && a != "--apply"))
        throw new ArgumentException("Unknown option.");
    var positional = args.Where(a => !a.StartsWith("--")).ToArray();
    if (positional.Length != 2)
        throw new ArgumentException("Usage: <manifest.json> <media-directory> [--apply]");
    var manifest = await ReadingImportService.ReadAsync(positional[0], positional[1]);
    Console.WriteLine($"Validated {manifest.Articles.Count} articles, {manifest.Articles.Sum(a => a.Media.Count(m => m.Status == "Downloaded"))} local images.");
    if (!args.Contains("--apply"))
    {
        Console.WriteLine("DRY RUN: no database connection or writes.");
        return;
    }

    await using var db = new JapaneseAIDbContextFactory().CreateDbContext([]);
    var result = await ReadingImportService.ImportAsync(db, manifest);
    Console.WriteLine($"Test DB: inserted={result.Inserted}, updated={result.Updated}, skipped={result.Skipped}");
}
catch (Exception e)
{
    Console.Error.WriteLine(e.Message);
    Environment.ExitCode = 1;
}
