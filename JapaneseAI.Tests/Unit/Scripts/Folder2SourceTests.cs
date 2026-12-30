using JapaneseAI.DAL.Entities;
using JapaneseAI.ScriptsImporter;
using Xunit;

namespace JapaneseAI.Scripts.Tests;
[Trait("Category", "Unit")]
public class Folder2SourceTests
{
    private static ScriptAudio Audio() => new()
    {
        SourceRevision = "85b04001d6c45ac0c68a4e78b0493460e275cd1a",
        SourceFile = "audio/2/a.mp3",
        License = "GPL-3.0 (repository)",
        SourceUrl = "https://github.com/Kuuuube/kana-quiz-sounds/blob/85b04001d6c45ac0c68a4e78b0493460e275cd1a/audio/2/a.mp3",
        LicenseUrl = "https://github.com/Kuuuube/kana-quiz-sounds/blob/85b04001d6c45ac0c68a4e78b0493460e275cd1a/LICENSE"
    };
    [Fact]
    public void AcceptsPinnedFolderTwoWithRepositoryLicense()
    {
        Assert.True(ScriptsImportService.HasAllowedSource(Audio()));
    }

    [Theory]
    [InlineData("https://github.com/other/repo/blob/master/audio/2/a.mp3")]
    [InlineData("https://github.com/Kuuuube/kana-quiz-sounds/blob/master/audio/2/a.mp3")]
    [InlineData("https://github.com/Kuuuube/kana-quiz-sounds/blob/85b04001d6c45ac0c68a4e78b0493460e275cd1a/audio/1/a.mp3")]
    public void RejectsOtherRepositoriesUnpinnedAndOtherFolders(string url)
    {
        var audio = Audio();
        audio.SourceUrl = url;
        Assert.False(ScriptsImportService.HasAllowedSource(audio));
    }

    [Fact]
    public void DoesNotRelabelRepositoryAudioAsPublicDomain()
    {
        var audio = Audio();
        audio.License = "Public domain";
        Assert.False(ScriptsImportService.HasAllowedSource(audio));
    }

    [Fact]
    public void KeepsOriginalMp3InsideStorageRoot()
    {
        var key = "originals/" + new string('a', 64) + ".mp3";
        Assert.Equal(Path.Combine(Path.GetFullPath(Path.GetTempPath()), key.Replace('/', Path.DirectorySeparatorChar)), ScriptsImportService.MediaPath(Path.GetTempPath(), key));
    }
}
