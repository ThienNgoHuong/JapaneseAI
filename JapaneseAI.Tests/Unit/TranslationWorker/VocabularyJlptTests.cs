using JapaneseAI.BLL.Services;
using JapaneseAI.DAL.Repositories;

namespace JapaneseAI.Tests.Unit.TranslationWorker;
[Trait("Category", "Unit")]
public sealed class VocabularyJlptTests
{
    private static readonly VocabularyJlptSource[] Sources = [new(1, "日本", "にほん", ["Japan"]), new(2, "学ぶ", "まなぶ", ["learn"])];
    [Fact]
    public void ValidResultsKeepExactSourceAndFingerprint()
    {
        var result = VocabularyJlptPolicy.Parse("{\"results\":[[2,4],[1,5]]}", Sources);
        Assert.Equal(2, result.Length);
        Assert.Equal(2, result[0].Source.Id);
        Assert.Equal(4, result[0].Level);
        Assert.Equal(Sources[1].Hash(), result[0].SourceHash);
    }

    [Theory]
    [InlineData("{\"results\":[[1,5]]}")]
    [InlineData("{\"results\":[[1,5],[1,4]]}")]
    [InlineData("{\"results\":[[1,5],[9,4]]}")]
    [InlineData("{\"results\":[[1,0],[2,4]]}")]
    [InlineData("{\"results\":[[1,6],[2,4]]}")]
    [InlineData("{\"results\":[[\"1\",5],[2,4]]}")]
    public void RejectsMissingDuplicateUnknownOrInvalidLevels(string json) => Assert.Throws<InvalidDataException>(() => VocabularyJlptPolicy.Parse(json, Sources));
    [Fact]
    public void SourceHashChangesWhenContextChanges()
    {
        Assert.NotEqual(Sources[0].Hash(), (Sources[0] with
        {
            Reading = "にっぽん"
        }).Hash());
    }
}
