using JapaneseAI.TranslationWorker.Services;
using Xunit;

namespace JapaneseAI.TranslationWorker.Tests;

[Trait("Category","Unit")]
public sealed class KanjiMeaningCoverageTests
{
    private static readonly List<string> EnglishA = new()
    {
        "Asia", "rank next", "come after", "-ous"
    };

    [Fact]
    public void MissingSuffix_IsDetected()
    {
        var result = KanjiMeaningCoverageValidator.Validate(
            1, "亜", EnglishA,
            new List<string> { "châu Á", "hạng nhì", "đứng sau" });

        Assert.True(result.NeedsReview);
        Assert.Contains("-ous", result.MissingMeaningCandidates);
    }

    [Fact]
    public void KanjiAi_HasNoSuffixWarning()
    {
        var result = KanjiMeaningCoverageValidator.Validate(
            6, "愛",
            new List<string> { "love", "affection", "favourite" },
            new List<string>
            {
                "yêu", "tình yêu", "tình cảm", "ưa thích"
            });

        Assert.False(result.NeedsReview);
        Assert.Empty(result.MissingMeaningCandidates);
    }

    [Fact]
    public void ExplainedSuffix_IsAccepted()
    {
        var result = KanjiMeaningCoverageValidator.Validate(
            1, "亜", EnglishA,
            new List<string>
            {
                "châu Á", "hạng nhì", "đứng sau", "hậu tố ous"
            });

        Assert.False(result.NeedsReview);
        Assert.Empty(result.MissingMeaningCandidates);
    }
}
