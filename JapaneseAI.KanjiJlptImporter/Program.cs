using System.Text;
using System.Text.Json;
using JapaneseAI.BLL.Services;
using JapaneseAI.KanjiJlptImporter;
using Npgsql;

try
{
    Console.OutputEncoding = Encoding.UTF8;
    if (args.Any(x => x is not ("--apply" or "--main")))
        throw new ArgumentException("Usage: [--apply] [--main]");
    var connectionString = Environment.GetEnvironmentVariable("KANJI_JLPT_CONNECTION") ?? throw new InvalidOperationException("Set KANJI_JLPT_CONNECTION.");
    var database = new NpgsqlConnectionStringBuilder(connectionString).Database;
    var expected = args.Contains("--main") ? "japanese_ai_db" : "japanese_ai_test_db";
    if (database != expected)
        throw new InvalidOperationException("Database does not match explicit target: " + expected);
    var apply = args.Contains("--apply");
    var root = Environment.GetEnvironmentVariable("KANJI_JLPT_AUDIT_ROOT");
    if (apply && string.IsNullOrWhiteSpace(root))
        throw new InvalidOperationException("Set KANJI_JLPT_AUDIT_ROOT for rollback records.");
    var catalog = new HanabiraKanjiCatalog();
    await using var connection = new NpgsqlConnection(connectionString);
    await connection.OpenAsync();
    await using var transaction = await connection.BeginTransactionAsync();
    await using (var timeout = new NpgsqlCommand("SET LOCAL lock_timeout='5s'; SET LOCAL statement_timeout='60s'", connection, transaction))
        await timeout.ExecuteNonQueryAsync();
    var plan = await JlptImport.PlanAsync(connection, transaction, catalog, apply);
    Console.WriteLine($"DB={database}; source={catalog.Hash}; matched={plan.Matched}; changed={plan.Changes.Count}; unchanged={plan.Matched - plan.Changes.Count}; missing={plan.Missing.Count}; outside source preserved={plan.PreservedOutsideSource}");
    if (plan.Missing.Count > 0)
        Console.WriteLine("Unmatched (first 20): " + string.Join(" ", plan.Missing.Take(20)));
    if (!apply)
    {
        await transaction.RollbackAsync();
        Console.WriteLine("DRY RUN: no writes.");
        return;
    }

    var run = DateTimeOffset.UtcNow.ToString("yyyyMMddTHHmmssfffZ") + "-" + database;
    Directory.CreateDirectory(root!);
    var path = Path.Combine(root!, run + ".json");
    var jsonOptions = new JsonSerializerOptions
    {
        WriteIndented = true
    };
    object Audit(string status) => new
    {
        run,
        database,
        status,
        catalog.Hash,
        catalog.Snapshot.SourceUrl,
        catalog.Snapshot.RetrievedAt,
        plan
    };
    // Persist old values before any writes. A failed transaction leaves a prepared audit.
    await File.WriteAllTextAsync(path, JsonSerializer.Serialize(Audit("prepared"), jsonOptions), Encoding.UTF8);
    var sql = new StringBuilder("-- Review before executing. Aborts if a previously updated value has changed.\nBEGIN;\nDO $rollback$\nBEGIN\n");
    sql.AppendLine($"IF current_database() <> '{database}' THEN RAISE EXCEPTION 'Wrong rollback database'; END IF;");
    foreach (var change in plan.Changes)
    {
        sql.AppendLine($"UPDATE \"Kanjis\" SET \"JlptLevel\"={(change.Previous?.ToString() ?? "NULL")} WHERE \"Id\"={change.Id} AND \"Literal\"='{change.Literal.Replace("'", "''")}' AND \"JlptLevel\"={change.Level};");
        sql.AppendLine("IF NOT FOUND THEN RAISE EXCEPTION 'Rollback conflict: no changes committed'; END IF;");
    }

    sql.AppendLine("END;\n$rollback$;\nCOMMIT;");
    await File.WriteAllTextAsync(Path.Combine(root!, run + "-rollback.sql"), sql.ToString(), Encoding.UTF8);
    async Task<string> PreservationHash()
    {
        await using var check = new NpgsqlCommand("SELECT md5(COALESCE(string_agg((CASE WHEN \"Literal\"=ANY(@literals) THEN to_jsonb(k)-'JlptLevel' ELSE to_jsonb(k) END)::text, ',' ORDER BY \"Id\"),'')) FROM \"Kanjis\" k", connection, transaction);
        check.Parameters.AddWithValue("literals", catalog.Snapshot.Items.Select(x => x.Literal).ToArray());
        return (string)(await check.ExecuteScalarAsync())!;
    }

    var preservedBefore = await PreservationHash();
    await JlptImport.ApplyAsync(connection, transaction, plan);
    if (preservedBefore != await PreservationHash())
        throw new InvalidOperationException("Unexpected change outside approved JLPT fields; transaction aborted.");
    var remaining = await JlptImport.PlanAsync(connection, transaction, catalog, false);
    if (remaining.Changes.Count != 0)
        throw new InvalidOperationException("JLPT verification failed; transaction aborted.");
    await transaction.CommitAsync();
    await File.WriteAllTextAsync(path, JsonSerializer.Serialize(Audit("committed"), jsonOptions), Encoding.UTF8);
    Console.WriteLine($"COMMITTED: {plan.Changes.Count} JLPT updates. Audit: {path}");
}
catch (Exception error)
{
    // Never echo connection strings, keys or provider diagnostics that could contain them.
    Console.Error.WriteLine(error is PostgresException p ? "Database operation failed: " + p.SqlState : error is NpgsqlException ? "Database connection/operation failed." : error.Message);
    Environment.ExitCode = 1;
}
