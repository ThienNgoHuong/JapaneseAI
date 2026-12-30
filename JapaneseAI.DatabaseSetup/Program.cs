using System.Diagnostics;
using System.Text.Json;
using JapaneseAI.DAL.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

var root = Path.GetFullPath(args.SkipWhile(x => x != "--repo").Skip(1).FirstOrDefault() ?? Directory.GetCurrentDirectory());
var config = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(root, "JapaneseAI.Api/appsettings.json"))).RootElement.GetProperty("ConnectionStrings");
var main = config.GetProperty("DefaultConnection").GetString()!;
var test = config.TryGetProperty("TestConnection", out var testValue) ? testValue.GetString()! : config.GetProperty("AuthConnection").GetString()!;
if (new NpgsqlConnectionStringBuilder(main).Database != "japanese_ai_db" || new NpgsqlConnectionStringBuilder(test).Database != "japanese_ai_test_db")
    throw new InvalidOperationException("Expected named local main/test databases. No writes performed.");
JapaneseAIDbContext Db(string value) =>
    new(new DbContextOptionsBuilder<JapaneseAIDbContext>().UseNpgsql(value, o => o.MigrationsHistoryTable("__JapaneseAIMigrationsHistory")).Options);
try
{
    if (args.Contains("--tatoeba-status"))
    {
        foreach (var value in new[]
        {
            main,
            test
        }

        )
        {
            await using var connection = new NpgsqlConnection(value);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand("""
                SELECT json_build_object(
                  'sentences', (SELECT count(*) FROM "ExampleSentences"),
                  'furigana', (SELECT count(*) FROM "ExampleSentences" WHERE "FuriganaJson" IS NOT NULL),
                  'indices', (SELECT count(*) FROM "ExampleSentenceIndices"),
                  'vietnamese', (SELECT count(*) FROM "ExampleTranslations" WHERE "Language"='vie'),
                  'english', (SELECT count(*) FROM "ExampleTranslations" WHERE "Language"='eng'),
                  'sentencesWithEnglish', (SELECT count(DISTINCT "ExampleSentenceId") FROM "ExampleTranslations" WHERE "Language"='eng'))::text
                """, connection);
            Console.WriteLine(connection.Database + ": " + await command.ExecuteScalarAsync());
        }
    }
    else if (args.Contains("--inspect"))
    {
        foreach (var value in new[]
        {
            main,
            test
        }

        )
        {
            await using var db = Db(value);
            await db.Database.OpenConnectionAsync();
            Console.WriteLine("SCHEMA " + db.Database.GetDbConnection().Database);
            await Verify(db, allowMissing: true);
        }
    }
    else if (args.Contains("--merge-test-into-main") && args.Contains("--apply"))
    {
        var backup = await Backup(root, main, test);
        Console.WriteLine("BACKUP verified: " + Path.GetFileName(backup));
        await using (var source = Db(test))
        {
            await Verify(source, allowMissing: false);
            // The one-time authorized card reset was completed during this refactor; future merges preserve cards.
        }

        await using (var db = Db(main))
        {
            await Verify(db, allowMissing: true);
            await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
            var created = await EnsureMissing(db);
            await CopyData(test, db, created);
            await Verify(db, allowMissing: false);
            await Adopt(db);
            await transaction.CommitAsync();
        }

        await using (var db = Db(test))
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            await Verify(db, false);
            await Adopt(db);
            await tx.CommitAsync();
        }

        Console.WriteLine("MERGE complete: main rows preserved, duplicates skipped; both databases adopted the unified baseline.");
    }
    else if ((args.Contains("--migrate-test") || args.Contains("--migrate-main")) && args.Contains("--apply"))
    {
        var target = args.Contains("--migrate-main") ? main : test;
        if (args.Contains("--migrate-main"))
            await Backup(root, main, test);
        await using var db = Db(target);
        await db.Database.MigrateAsync();
        await Verify(db, false);
        Console.WriteLine("Unified migrations applied: " + db.Database.GetDbConnection().Database);
    }
    else if (args.Contains("--check"))
    {
        await using var db = Db(test);
        await Verify(db, false);
        Console.WriteLine("Pending unified migrations (test): " + (await db.Database.GetPendingMigrationsAsync()).Count());
    }
    else
        throw new InvalidOperationException("Use --inspect | --check | --migrate-test --apply | --migrate-main --apply | --merge-test-into-main --apply [--repo path].");
}
catch (Exception e)
{
    Console.Error.WriteLine(e is NpgsqlException ? "Database operation failed; transaction rolled back. Check schema report and backup." : e.Message);
    Environment.ExitCode = 1;
}

static string Q(string text) => "\"" + text.Replace("\"", "\"\"") + "\"";
static string Name(ITable table) => Q(table.Schema ?? "public") + "." + Q(table.Name);
static async Task<HashSet<string>> Existing(JapaneseAIDbContext db)
{
    var result = new HashSet<string>();
    await db.Database.OpenConnectionAsync();
    await using var command = db.Database.GetDbConnection().CreateCommand();
    command.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
    command.CommandText = "SELECT table_schema||'.'||table_name FROM information_schema.tables WHERE table_type='BASE TABLE' AND table_schema IN ('public','auth')";
    await using var reader = await command.ExecuteReaderAsync();
    while (await reader.ReadAsync())
        result.Add(reader.GetString(0));
    return result;
}

static async Task Verify(JapaneseAIDbContext db, bool allowMissing)
{
    var existing = await Existing(db);
    var errors = new List<string>();
    foreach (var table in db.Model.GetRelationalModel().Tables)
    {
        var key = (table.Schema ?? "public") + "." + table.Name;
        if (!existing.Contains(key))
        {
            Console.WriteLine("MISSING " + key);
            if (!allowMissing)
                errors.Add(key);
            continue;
        }

        await using var cmd = db.Database.GetDbConnection().CreateCommand();
        cmd.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
        cmd.CommandText = "SELECT a.attname,format_type(a.atttypid,a.atttypmod),NOT a.attnotnull FROM pg_attribute a WHERE a.attrelid=CAST(@table AS regclass) AND a.attnum>0 AND NOT a.attisdropped";
        var parameter = cmd.CreateParameter();
        parameter.ParameterName = "table";
        parameter.Value = Name(table);
        cmd.Parameters.Add(parameter);
        var columns = new Dictionary<string, (string, bool)>();
        await using (var reader = await cmd.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
                columns.Add(reader.GetString(0), (reader.GetString(1), reader.GetBoolean(2)));
        }

        foreach (var column in table.Columns)
            if (!columns.TryGetValue(column.Name, out var actual) || actual.Item1 != column.StoreType || actual.Item2 != column.IsNullable)
                errors.Add(key + "." + column.Name + ": expected " + column.StoreType + " nullable=" + column.IsNullable);
        cmd.Parameters.Clear();
        cmd.CommandText = "SELECT c.conname FROM pg_constraint c WHERE c.conrelid=CAST(@table AS regclass) AND c.contype IN ('p','f') UNION SELECT indexname FROM pg_indexes WHERE schemaname=@schema AND tablename=@name";
        foreach (var (n, v) in new[]
        {
            ("table", Name(table)),
            ("schema", table.Schema ?? "public"),
            ("name", table.Name)
        }

        )
        {
            var p = cmd.CreateParameter();
            p.ParameterName = n;
            p.Value = v;
            cmd.Parameters.Add(p);
        }

        var constraints = new HashSet<string>();
        await using (var reader = await cmd.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
                constraints.Add(reader.GetString(0));
        }

        if (table.PrimaryKey is not null && !constraints.Contains(table.PrimaryKey.Name))
            errors.Add(key + ": missing PK " + table.PrimaryKey.Name);
        foreach (var fk in table.ForeignKeyConstraints)
            if (!constraints.Contains(fk.Name))
                errors.Add(key + ": missing FK " + fk.Name);
        foreach (var index in table.Indexes)
            if (!constraints.Contains(index.Name))
                errors.Add(key + ": missing index " + index.Name);
    }

    foreach (var error in errors)
        Console.WriteLine("SCHEMA MISMATCH " + error);
    if (errors.Count > 0)
        throw new InvalidOperationException("Schema verification failed: " + errors.Count + " mismatch(es). No baseline adopted.");
    Console.WriteLine("Schema verified for " + db.Model.GetRelationalModel().Tables.Count() + " mapped tables.");
}

static async Task<HashSet<string>> EnsureMissing(JapaneseAIDbContext db)
{
    var existing = await Existing(db);
    var assembly = db.GetService<IMigrationsAssembly>();
    var first = assembly.Migrations.First();
    var migration = assembly.CreateMigration(first.Value, db.Database.ProviderName!);
    var created = new HashSet<string>();
    var operations = new List<MigrationOperation>();
    foreach (var operation in migration.UpOperations)
    {
        if (operation is EnsureSchemaOperation)
            operations.Add(operation);
        else if (operation is CreateTableOperation table && !existing.Contains((table.Schema ?? "public") + "." + table.Name))
        {
            created.Add((table.Schema ?? "public") + "." + table.Name);
            operations.Add(operation);
        }
        else if (operation is CreateIndexOperation index && created.Contains((index.Schema ?? "public") + "." + index.Table))
            operations.Add(operation);
        else if (operation is not (CreateTableOperation or CreateIndexOperation))
            throw new InvalidOperationException("Baseline contains unsupported operation: " + operation.GetType().Name);
    }

    foreach (var command in db.GetService<IMigrationsSqlGenerator>().Generate(operations, db.Model))
        await db.Database.ExecuteSqlRawAsync(command.CommandText);
    Console.WriteLine("Additive schema: created " + created.Count + " missing tables.");
    return created;
}

static async Task CopyData(string sourceConnection, JapaneseAIDbContext target, HashSet<string> created)
{
    await using var source = new NpgsqlConnection(sourceConnection);
    await source.OpenAsync();
    await using var snapshot = await source.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead);
    await using (var readOnly = new NpgsqlCommand("SET TRANSACTION READ ONLY", source, snapshot))
        await readOnly.ExecuteNonQueryAsync();
    var remaining = target.Model.GetRelationalModel().Tables.ToList();
    var done = new HashSet<string>();
    while (remaining.Count > 0)
    {
        var ready = remaining.Where(table => table.ForeignKeyConstraints.All(fk => fk.PrincipalTable == table || done.Contains(Name(fk.PrincipalTable)))).ToList();
        if (ready.Count == 0)
            throw new InvalidOperationException("Unexpected circular foreign keys; abort merge.");
        foreach (var table in ready)
        {
            var names = table.Columns.Select(c => c.Name).ToArray();
            var columns = string.Join(",", names.Select(Q));
            await using var select = new NpgsqlCommand("SELECT " + columns + " FROM " + Name(table), source, snapshot);
            await using var reader = await select.ExecuteReaderAsync();
            await using var insert = new NpgsqlCommand("INSERT INTO " + Name(table) + " (" + columns + ") VALUES (" + string.Join(",", names.Select((_, i) => "@p" + i)) + ") ON CONFLICT DO NOTHING", (NpgsqlConnection)target.Database.GetDbConnection(), (NpgsqlTransaction)target.Database.CurrentTransaction!.GetDbTransaction());
            for (var i = 0; i < names.Length; i++)
                insert.Parameters.Add(new NpgsqlParameter("p" + i, DBNull.Value) { DataTypeName = reader.GetDataTypeName(i) });
            long added = 0, skipped = 0;
            while (await reader.ReadAsync())
            {
                for (var i = 0; i < names.Length; i++)
                    insert.Parameters[i].Value = reader.GetValue(i);
                if (await insert.ExecuteNonQueryAsync() == 1)
                    added++;
                else
                    skipped++;
            }

            Console.WriteLine($"MERGE {Name(table)} inserted={added} skipped={skipped}");
            remaining.Remove(table);
            done.Add(Name(table));
        }
    }

    // Only new identity tables need advancing; existing main sequences remain untouched.
    foreach (var table in target.Model.GetRelationalModel().Tables.Where(t => created.Contains((t.Schema ?? "public") + "." + t.Name)))
    {
        foreach (var column in table.Columns)
        {
            await using var cmd = new NpgsqlCommand("SELECT pg_get_serial_sequence(@table,@column)", (NpgsqlConnection)target.Database.GetDbConnection(), (NpgsqlTransaction)target.Database.CurrentTransaction!.GetDbTransaction());
            cmd.Parameters.AddWithValue("table", Name(table));
            cmd.Parameters.AddWithValue("column", column.Name);
            if (await cmd.ExecuteScalarAsync() is not string sequence)
                continue;
            cmd.CommandText = "SELECT setval(CAST(@sequence AS regclass),COALESCE(MAX(" + Q(column.Name) + "),1),COUNT(*)>0) FROM " + Name(table);
            cmd.Parameters.Clear();
            cmd.Parameters.AddWithValue("sequence", sequence);
            await cmd.ExecuteScalarAsync();
        }
    }

    await snapshot.RollbackAsync();
}

static async Task Adopt(JapaneseAIDbContext db)
{
    var history = db.GetService<IHistoryRepository>();
    await db.Database.ExecuteSqlRawAsync(history.GetCreateIfNotExistsScript());
    var baseline = db.GetService<IMigrationsAssembly>().Migrations.First().Key;
    if (!(await history.GetAppliedMigrationsAsync()).Any(x => x.MigrationId == baseline))
        await db.Database.ExecuteSqlRawAsync(history.GetInsertScript(new HistoryRow(baseline, ProductInfo.GetVersion())));
    Console.WriteLine("Unified migration baseline recorded without replaying old migrations.");
}

static async Task<string> Backup(string root, string main, string test)
{
    var directory = Path.Combine(root, "data/database-backups", DateTime.UtcNow.ToString("yyyyMMddTHHmmssZ"));
    Directory.CreateDirectory(directory);
    var parent = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "PostgreSQL");
    var dump = Directory.GetDirectories(parent).OrderByDescending(x => x).Select(x => Path.Combine(x, "bin/pg_dump.exe")).FirstOrDefault(File.Exists) ?? throw new InvalidOperationException("Install pg_dump before database changes.");
    foreach (var value in new[]
    {
        main,
        test
    }

    )
    {
        var cs = new NpgsqlConnectionStringBuilder(value);
        var file = Path.Combine(directory, cs.Database + ".dump");
        var start = new ProcessStartInfo(dump)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true
        };
        start.ArgumentList.Add("--format=custom");
        start.ArgumentList.Add("--file=" + file);
        start.Environment["PGHOST"] = cs.Host;
        start.Environment["PGPORT"] = cs.Port.ToString();
        start.Environment["PGUSER"] = cs.Username;
        start.Environment["PGPASSWORD"] = cs.Password;
        start.Environment["PGDATABASE"] = cs.Database;
        using var process = Process.Start(start)!;
        var stderr = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        await stderr;
        if (process.ExitCode != 0 || !File.Exists(file) || new FileInfo(file).Length < 100)
            throw new InvalidOperationException("Database backup failed. No database writes performed.");
        Console.WriteLine("BACKUP " + cs.Database + " bytes=" + new FileInfo(file).Length);
    }

    return directory;
}
