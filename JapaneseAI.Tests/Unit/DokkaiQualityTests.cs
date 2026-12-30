using JapaneseAI.BLL.DTOs.Dokkai;
using JapaneseAI.BLL.Services;

namespace JapaneseAI.Tests.Unit;
public class DokkaiQualityTests
{
    public static IEnumerable<object[]> Presets()
    {
        for (var level = 1; level <= 5; level++)
            foreach (var kind in new[]
            {
                "short",
                "medium",
                "long",
                "thematic",
                "integrated"
            }

            )
            {
                try
                {
                    DokkaiPolicy.Count(level, kind);
                }
                catch (ArgumentException)
                {
                    continue;
                }

                yield return [level, kind];
            }
    }

    public static DokkaiContent Content(int level, string kind, int characters, int? paragraphCount = null)
    {
        var docs = kind == "integrated" ? 2 : 1;
        var min = DokkaiPolicy.ParagraphBounds(kind).Min;
        var paragraphs = paragraphCount ?? min;
        var texts = new List<string>();
        var remaining = characters;
        for (var d = 0; d < docs; d++)
        {
            var count = d == docs - 1 ? remaining : characters / docs;
            remaining -= count;
            var chunks = Enumerable.Range(0, paragraphs).Select(p => new string('日', count / paragraphs + (p < count % paragraphs ? 1 : 0)));
            texts.Add(string.Join("\n\n", chunks));
        }

        return new("Fixture", texts.ToArray(), Enumerable.Range(0, DokkaiPolicy.Count(level, kind)).Select(n => new DokkaiQuestion("Question " + n, ["A", "B", "C", "D"], n % 4, "Explanation", null, "日")).ToArray());
    }

    [Theory, MemberData(nameof(Presets))]
    public void ExactLengthBoundariesAcceptedAndOutsideRejected(int level, string kind)
    {
        var target = DokkaiPolicy.Length(level, kind);
        var (min, max) = DokkaiPolicy.LengthBounds(target);
        DokkaiPolicy.Validate(Content(level, kind, min), level, kind);
        DokkaiPolicy.Validate(Content(level, kind, max), level, kind);
        Assert.Throws<ArgumentException>(() => DokkaiPolicy.Validate(Content(level, kind, min - 1), level, kind));
        Assert.Throws<ArgumentException>(() => DokkaiPolicy.Validate(Content(level, kind, max + 1), level, kind));
    }

    [Theory, MemberData(nameof(Presets))]
    public void ParagraphBoundaries(int level, string kind)
    {
        var target = DokkaiPolicy.Length(level, kind);
        var (min, max) = DokkaiPolicy.ParagraphBounds(kind);
        DokkaiPolicy.Validate(Content(level, kind, target, min), level, kind);
        if (min > 1)
            Assert.Throws<ArgumentException>(() => DokkaiPolicy.Validate(Content(level, kind, target, min - 1), level, kind));
        if (kind != "integrated")
        {
            DokkaiPolicy.Validate(Content(level, kind, target, max), level, kind);
            Assert.Throws<ArgumentException>(() => DokkaiPolicy.Validate(Content(level, kind, target, max + 1), level, kind));
        }
    }

    [Fact]
    public void IntegratedChecksEachDocumentNotCombinedParagraphCount()
    {
        var c = Content(2, "integrated", 600);
        c = c with
        {
            Passages = [new string('日', 300), string.Join("\n\n", Enumerable.Repeat(new string('日', 75), 4))]
        };
        Assert.Throws<ArgumentException>(() => DokkaiPolicy.Validate(c, 2, "integrated"));
    }

    [Fact]
    public void HalfAndFullWidthWhitespaceUseSameNormalization()
    {
        Assert.Equal(2, DokkaiPolicy.CharacterCount("𠮷　田 \t\r\n"));
        Assert.True(DokkaiPolicy.EvidenceMatches(["𠮷　田 \r\nへ"], "𠮷田\tへ"));
    }

    [Fact]
    public void NormalizeParagraphsIgnoresEmptyAndWhitespaceOnlyBlocks()
    {
        Assert.Equal(new[] { "A", "B" }, DokkaiPolicy.Paragraphs("\r\n\r\n A \r\n　 \r\n B\r\n\r\n"));
    }

    [Fact]
    public void EvidenceIsPreserved()
    {
        var c = Content(5, "short", 80);
        var evidence = "　日\r\n日 ";
        c = c with
        {
            Questions = [c.Questions[0] with
            {
                Evidence = evidence
            }

            ]
        };
        Assert.Equal(evidence, DokkaiPolicy.Validate(c, 5, "short").Questions[0].Evidence);
    }

    [Fact]
    public void EvidenceCannotCrossDocumentsOrChangePunctuation()
    {
        Assert.False(DokkaiPolicy.EvidenceMatches(["ab", "cd"], "b c"));
        Assert.False(DokkaiPolicy.EvidenceMatches(["今日は、晴れ。"], "今日は晴れ。"));
    }

    [Fact]
    public void RoundingIsAwayFromZero()
    {
        Assert.Equal((135, 180), DokkaiPolicy.LengthBounds(150));
        Assert.Equal((495, 660), DokkaiPolicy.LengthBounds(550));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 1)]
    [InlineData(100, 1)]
    public void LegacyRetrySettingIsCapped(int configured, int expected) => Assert.Equal(expected, DokkaiPolicy.RetryLimit(configured));
    [Fact]
    public void N4MediumUsesCharacterBoundariesAndConcreteParagraphBudget()
    {
        Assert.Equal((405, 540), DokkaiPolicy.LengthBounds(DokkaiPolicy.Length(4, "medium")));
        var prompt = DokkaiPrompt.Build(4, "medium", 450);
        Assert.Contains("3 substantive paragraph(s)", prompt);
        Assert.Contains("150 non-whitespace characters", prompt);
    }

    [Fact]
    public void RetryLengthFeedbackQuantifiesMissingCharactersWithoutCopyingUntrustedText()
    {
        var feedback = DokkaiPolicy.RetryLengthFeedback("Invalid provider content: Passage length 280 characters; SECRET_INPUT", 4, "medium");
        Assert.Contains("Expand by approximately 170", feedback);
        Assert.Contains("405–540", feedback);
        Assert.DoesNotContain("SECRET_INPUT", feedback);
        Assert.Null(DokkaiPolicy.RetryLengthFeedback("arbitrary error", 4, "medium"));
    }
}
