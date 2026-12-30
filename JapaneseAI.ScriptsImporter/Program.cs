using JapaneseAI.DAL.Context;
using JapaneseAI.ScriptsImporter;

try
{
    if (args.Any(a => a.StartsWith("--") && a != "--apply"))
        throw new ArgumentException("Unknown option.");
    var paths = args.Where(a => !a.StartsWith("--")).ToArray();
    if (paths.Length != 2)
        throw new ArgumentException("Usage: <manifest.json> <audio-directory> [--apply]");
    var manifest = await ScriptsImportService.ReadAsync(paths[0], paths[1]);
    Console.WriteLine($"Validated {manifest.Characters.Count} kana and {manifest.Audios.Count} audio files.");
    if (!args.Contains("--apply"))
    {
        Console.WriteLine("DRY RUN: no database connection or writes.");
        return;
    }

    await using var db = new JapaneseAIDbContextFactory().CreateDbContext([]);
    var result = await ScriptsImportService.ImportAsync(db, manifest);
    Console.WriteLine($"Test DB: inserted={result.Inserted}, audio updated={result.Updated}, audio unchanged={result.Skipped}");
}
catch (Exception error)
{
    Console.Error.WriteLine(error.Message);
    Environment.ExitCode = 1;
}
