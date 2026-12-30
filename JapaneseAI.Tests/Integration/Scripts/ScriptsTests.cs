using JapaneseAI.BLL.Services;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories;
using JapaneseAI.DAL.Repositories.Interfaces;
using JapaneseAI.ScriptsImporter;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace JapaneseAI.Scripts.Tests;
[Trait("Category", "Integration")]
public class ScriptsTests
{
    private sealed class FakeRepository : IScriptRepository
    {
        public Task<List<KanaCharacter>> KanaAsync(string script, CancellationToken token) =>
            Task.FromResult(new List<KanaCharacter> { new() { Id = 1, Script = script, Symbol = "あ", Romaji = "a", Audio = new() { Id = 7, PlaybackHash = new string('a', 64), Duration = 2 } }, new() { Id = 2, Script = script, Symbol = "お", Romaji = "o", Audio = null } });
        public Task<ScriptAudio?> AudioAsync(int id, CancellationToken token) => Task.FromResult<ScriptAudio?>(null);
    }

    [Theory]
    [InlineData("kanji")]
    [InlineData("unknown")]
    [InlineData("")]
    public async Task RejectsUnsupportedScript(string script) =>
        await Assert.ThrowsAsync<ArgumentException>(() => new ScriptService(new FakeRepository()).KanaAsync(script, default));
    [Fact]
    public async Task IncludesVersionedLocalUrlAndRepresentsPendingAudioAsNull()
    {
        var page = await new ScriptService(new FakeRepository()).KanaAsync("hiragana", default);
        Assert.Equal("/api/scripts/audio/7?v=aaaaaaaaaaaa", page.Items[0].Audio!.Url);
        Assert.Null(page.Items[1].Audio);
    }

    [Theory]
    [InlineData("../secrets.json")]
    [InlineData("playback/../../a.mp3")]
    [InlineData("playback/not-a-hash.mp3")]
    public void RejectsUnsafeStorageKeys(string key) =>
        Assert.Throws<InvalidDataException>(() => ScriptsImportService.MediaPath(Path.GetTempPath(), key));
}

[Trait("Category", "Integration")]
public sealed class ScriptsDatabaseFactAttribute : FactAttribute
{
    public ScriptsDatabaseFactAttribute()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("JAPANESEAI_TEST_CONNECTION")))
            Skip = "Set SCRIPTS_TEST_CONNECTION for the isolated test database.";
    }
}

[Trait("Category", "Integration")]
public class ScriptsDatabaseTests
{
    [ScriptsDatabaseFact]
    public async Task SharedRecordingsAndImportIdempotencyArePreserved()
    {
        var root = Environment.GetEnvironmentVariable("SCRIPTS_REPO_ROOT")!;
        var manifest = await ScriptsImportService.ReadAsync(Path.Combine(root, "data/script-audio/manifest.json"), Path.Combine(root, "data/script-audio"));
        await using var db = new JapaneseAIDbContextFactory().CreateDbContext([]);
        Assert.NotNull(db.Model.FindEntityType(typeof(KanaCharacter)));
        Assert.Equal(142, await db.KanaCharacters.CountAsync());
        Assert.Equal(71, await db.KanaCharacters.CountAsync(c => c.Script == "hiragana"));
        var before = await db.ScriptAudios.CountAsync();
        var result = await ScriptsImportService.ImportAsync(db, manifest);
        Assert.Equal(0, result.Inserted);
        Assert.Equal(before, await db.ScriptAudios.CountAsync());
        var a = await db.KanaCharacters.AsNoTracking().Where(c => c.SoundKey == "a").ToListAsync();
        Assert.Equal(2, a.Count);
        Assert.NotNull(a[0].AudioId);
        Assert.Equal(a[0].AudioId, a[1].AudioId);
        Assert.All(await db.ScriptAudios.ToListAsync(), recording => Assert.Equal("PendingHumanReview", recording.QualityStatus));
        var page = await new ScriptService(new ScriptRepository(db)).KanaAsync("katakana", default);
        Assert.Equal(71, page.Items.Count);
        Assert.Contains(page.Items, c => c.Symbol == "ア" && c.Audio != null);
    }
}
