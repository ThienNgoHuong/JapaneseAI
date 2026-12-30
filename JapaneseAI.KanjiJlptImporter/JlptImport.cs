using JapaneseAI.BLL.Services;
using Npgsql;
using NpgsqlTypes;

namespace JapaneseAI.KanjiJlptImporter;
public sealed record JlptChange(int Id, string Literal, int? Previous, int Level);
public sealed record JlptPlan(List<JlptChange> Changes, int Matched, List<string> Missing, int PreservedOutsideSource);
public static class JlptImport
{
    public static async Task<JlptPlan> PlanAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        HanabiraKanjiCatalog catalog,
        bool lockRows)
    {
        var levels = catalog.Snapshot.Items.ToDictionary(x => x.Literal, x => x.Level);
        var changes = new List<JlptChange>();
        var found = new HashSet<string>();
        await using (var command = new NpgsqlCommand("SELECT \"Id\", \"Literal\", \"JlptLevel\" FROM \"Kanjis\" WHERE \"Literal\" = ANY(@literals) ORDER BY \"Id\"" + (lockRows ? " FOR UPDATE" : ""), connection, transaction))
        {
            command.Parameters.AddWithValue("literals", levels.Keys.ToArray());
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                var literal = reader.GetString(1);
                if (!found.Add(literal))
                    throw new InvalidDataException("Duplicate database literal: " + literal);
                int? old = reader.IsDBNull(2) ? null : reader.GetInt32(2);
                if (old != levels[literal])
                    changes.Add(new(reader.GetInt32(0), literal, old, levels[literal]));
            }
        }

        await using var count = new NpgsqlCommand("SELECT count(*) FROM \"Kanjis\" WHERE NOT (\"Literal\" = ANY(@literals))", connection, transaction);
        count.Parameters.AddWithValue("literals", levels.Keys.ToArray());
        return new(changes, found.Count, levels.Keys.Except(found).ToList(), Convert.ToInt32(await count.ExecuteScalarAsync()));
    }

    public static async Task ApplyAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, JlptPlan plan)
    {
        foreach (var change in plan.Changes)
        {
            await using var command = new NpgsqlCommand("UPDATE \"Kanjis\" SET \"JlptLevel\"=@level WHERE \"Id\"=@id AND \"Literal\"=@literal AND \"JlptLevel\" IS NOT DISTINCT FROM @old", connection, transaction);
            command.Parameters.AddWithValue("level", change.Level);
            command.Parameters.AddWithValue("id", change.Id);
            command.Parameters.AddWithValue("literal", change.Literal);
            command.Parameters.AddWithValue("old", NpgsqlDbType.Integer, (object?)change.Previous ?? DBNull.Value);
            if (await command.ExecuteNonQueryAsync() != 1)
                throw new InvalidOperationException("Concurrent Kanji change; transaction aborted.");
        }
    }
}
