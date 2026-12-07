using JapaneseAI.TranslationWorker.Services;

namespace JapaneseAI.TranslationWorker.Tests;

[Trait("Category","Unit")]
public class VocabularySenseIdScopeTests
{
    [Fact] public void ExplicitIdsAreRetainedAndUnspecifiedScopeRemainsOptional()
    {
        Assert.Null(VocabularyTranslationCommand.ParseSenseIds(null));
        Assert.Equal(new[] { 35, 70, 105 }, VocabularyTranslationCommand.ParseSenseIds("35,70,105"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("1,,2")]
    [InlineData("1,1")]
    [InlineData("0,2")]
    [InlineData("-1")]
    [InlineData("1;DROP TABLE")]
    public void InvalidOrDuplicateIdScopeIsRejected(string ids) =>
        Assert.Throws<ArgumentException>(() => VocabularyTranslationCommand.ParseSenseIds(ids));

    [Fact] public void OversizedIdListIsRejected() => Assert.Throws<ArgumentException>(() =>
        VocabularyTranslationCommand.ParseSenseIds(string.Join(',', Enumerable.Range(1, 1001))));
}
