using JapaneseAI.BLL.DTOs.Dokkai;
using JapaneseAI.BLL.Services;

namespace JapaneseAI.Tests.Unit;
public class DokkaiPolicyTests
{
    [Theory]
    [InlineData(5, "short", 1)]
    [InlineData(4, "medium", 2)]
    [InlineData(3, "long", 4)]
    [InlineData(2, "integrated", 2)]
    [InlineData(1, "integrated", 3)]
    public void Counts(int level, string kind, int expected) => Assert.Equal(expected, DokkaiPolicy.Count(level, kind));
    [Theory]
    [InlineData(5, "long")]
    [InlineData(4, "integrated")]
    [InlineData(0, "short")]
    public void Unsupported(int level, string kind) => Assert.Throws<ArgumentException>(() => DokkaiPolicy.Count(level, kind));
    [Fact]
    public void MissingAnswerKeyIsNotSilentlyZero()
    {
        Assert.Throws<System.Text.Json.JsonException>(() => System.Text.Json.JsonSerializer.Deserialize<DokkaiQuestion>("{}"));
    }

    [Fact]
    public void ParagraphArrayForLongReadingIsOneDocument()
    {
        var c = new DokkaiContent("Long", [new string('a', 180), new string('b', 180), new string('c', 190)], Enumerable.Range(0, 4).Select(n => new DokkaiQuestion("Q" + n, ["a", "b", "c", "d"], 0, "Explanation", null, "aaa")).ToArray());
        var normalized = DokkaiPolicy.Validate(c, 3, "long");
        Assert.Single(normalized.Passages);
        Assert.Contains("\n\n", normalized.Passages[0]);
    }

    [Fact]
    public void TooShortLongReadingReportsActualLength()
    {
        var c = Valid();
        var e = Assert.Throws<ArgumentException>(() => DokkaiPolicy.Validate(c, 3, "long"));
        Assert.Contains("Passage length 80", e.Message);
    }

    [Fact]
    public void RandomTopicAlwaysUsesTheConfiguredCatalog()
    {
        for (var i = 0; i < 50; i++)
            Assert.Contains(DokkaiPolicy.RandomTopic(), DokkaiPolicy.Topics);
    }

    private static DokkaiContent Valid() =>
        new(null, [new string('a', 80)], [new("Question", ["a", "b", "c", "d"], 0, "Explanation", null, "aaa")]);
    [Fact]
    public void MissingOptionalTitleFallsBack() => Assert.NotEmpty(DokkaiPolicy.Validate(Valid(), 5, "short").Title!);
    [Fact]
    public void MissingPassageRejected() =>
        Assert.Throws<ArgumentException>(() => DokkaiPolicy.Validate(Valid() with { Passages = null! }, 5, "short"));
    [Fact]
    public void MissingQuestionRejected() =>
        Assert.Throws<ArgumentException>(() => DokkaiPolicy.Validate(Valid() with { Questions = [] }, 5, "short"));
    [Fact]
    public void InvalidAnswerRejected()
    {
        var c = Valid();
        Assert.Throws<ArgumentException>(() => DokkaiPolicy.Validate(c with { Questions = [c.Questions[0] with { Correct = 4 }] }, 5, "short"));
    }

    [Fact]
    public void DuplicateOptionsRejected()
    {
        var c = Valid();
        Assert.Throws<ArgumentException>(() => DokkaiPolicy.Validate(c with { Questions = [c.Questions[0] with { Options = ["a", "a", "b", "c"] }] }, 5, "short"));
    }

    [Fact]
    public void MissingEvidenceRejected()
    {
        var c = Valid();
        Assert.Throws<ArgumentException>(() => DokkaiPolicy.Validate(c with { Questions = [c.Questions[0] with { Evidence = "missing" }] }, 5, "short"));
    }

    [Fact]
    public void MissingBothExplanationsRejected()
    {
        var c = Valid();
        Assert.Throws<ArgumentException>(() => DokkaiPolicy.Validate(c with { Questions = [c.Questions[0] with { ExplanationVi = null, ExplanationEn = null }] }, 5, "short"));
    }

    [Fact]
    public void QuotaBoundaryUsesServerVietnamDay()
    {
        Assert.Equal(new DateOnly(2026, 12, 10), DokkaiPolicy.Day(DateTimeOffset.Parse("2026-12-09T17:00:00Z")));
        Assert.Equal(new DateOnly(2026, 12, 9), DokkaiPolicy.Day(DateTimeOffset.Parse("2026-12-09T16:59:59Z")));
    }
}
