using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace JapaneseAI.TranslationWorker.Tests;
[Trait("Category", "Integration")]
public class VocabularyReadingSimilarityTests
{
    [Theory]
    [InlineData("ソコガワ", "そこがわ")]
    [InlineData("ｿｺｶﾞﾜ", "そこがわ")]
    [InlineData("そこそこ", "そこそこ")]
    public void NormalizesKanaForReadingSeeds(string source, string expected) => Assert.Equal(expected, VocabularyReadingSimilarity.Normalize(source));
    [Fact]
    public void RepeatedReadingSharesTwoKanaWithDifferentWord()
    {
        var repeated = VocabularyReadingSimilarity.Prefixes(["そこそこ"]);
        var leather = VocabularyReadingSimilarity.Prefixes(["そこがわ"]);
        Assert.Contains("そこ", repeated.Intersect(leather));
        Assert.DoesNotContain("そ", repeated);
    }

    [Fact]
    public void SingleKanaAndNonReadingInputsDoNotBroadenSearch() => Assert.Empty(VocabularyReadingSimilarity.Prefixes(["そ", "底革", "%", "_", "hello"]));
    [VocabularyPostgresFact]
    public async Task RelatedQueryWorksBothDirectionsAndPaginatesWithoutDuplicates()
    {
        var cs = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable(VocabularyPostgresFactAttribute.Setting));
        Assert.Equal("japanese_ai_test_db", cs.Database);
        await using var db = new JapaneseAIDbContext(new DbContextOptionsBuilder<JapaneseAIDbContext>().UseNpgsql(cs.ConnectionString).Options);
        await db.Database.OpenConnectionAsync();
        using (var check = db.Database.GetDbConnection().CreateCommand())
        {
            check.CommandText = "SELECT current_database()";
            Assert.Equal("japanese_ai_test_db", await check.ExecuteScalarAsync());
        }

        Vocabulary Word(string word, string reading, params string[] readings) => new()
        {
            Word = word,
            Reading = reading,
            Meaning = "isolated related-reading test",
            Readings = readings.Select((r, i) => new VocabularyReading { Reading = r, SortOrder = i }).ToList()
        };
        var repeated = Word("そこそこ", "そこそこ", "そこそこ");
        var leather = Word("底革", "そこがわ", "そこがわ");
        var alternative = Word("fixture-alternative", "べつ", "ソコソコ");
        var unrelated = Word("fixture-unrelated", "そら", "そら");
        var words = new List<Vocabulary>
        {
            repeated,
            leather,
            alternative,
            unrelated
        };
        words.AddRange(Enumerable.Range(0, 24).Select(i => Word("fixture-" + i, "そこ" + (char)('\u3041' + i), "そこ" + (char)('\u3041' + i))));
        try
        {
            db.Vocabularies.AddRange(words);
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();
            var repository = new VocabularyRepository(db);
            var forward = await repository.GetRelatedAsync(repeated.Id, 50);
            Assert.Contains(forward, v => v.Id == leather.Id);
            Assert.Contains(forward, v => v.Id == alternative.Id);
            Assert.DoesNotContain(forward, v => v.Id == repeated.Id || v.Id == unrelated.Id);
            var backward = await repository.GetRelatedAsync(leather.Id, 50);
            Assert.Contains(backward, v => v.Id == repeated.Id);
            var first = await repository.GetRelatedAsync(repeated.Id, 10);
            var next = await repository.GetRelatedAsync(repeated.Id, 10, 10);
            Assert.Equal(10, first.Count);
            Assert.Equal(10, next.Count);
            Assert.Empty(first.Select(v => v.Id).Intersect(next.Select(v => v.Id)));
            Assert.Equal(forward.Take(20).Select(v => v.Id), first.Concat(next).Select(v => v.Id));
        }
        finally
        {
            db.ChangeTracker.Clear();
            var ids = words.Where(v => v.Id > 0).Select(v => v.Id).ToArray();
            await db.Vocabularies.Where(v => ids.Contains(v.Id) && v.Meaning == "isolated related-reading test").ExecuteDeleteAsync();
            Assert.False(await db.Vocabularies.AnyAsync(v => ids.Contains(v.Id)));
        }
    }
}
