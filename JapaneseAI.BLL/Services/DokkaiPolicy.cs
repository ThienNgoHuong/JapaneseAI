using System.Text;
using System.Text.RegularExpressions;
using JapaneseAI.BLL.DTOs.Dokkai;

namespace JapaneseAI.BLL.Services;
public static class DokkaiPolicy
{
    public static readonly string[] Topics = ["Daily life", "Travel", "Work", "School", "Culture", "Environment"];
    public static string RandomTopic() => Topics[Random.Shared.Next(Topics.Length)];
    public static bool IsSplitStageKind(string kind) => kind is "long" or "thematic" or "integrated";

    public static string TopicGroup(string topic)
    {
        var t = topic.ToLowerInvariant();
        foreach (var group in new[]
        {
            new[] { "Travel", "travel", "du lịch", "旅行", "観光" },
            new[] { "Work", "work", "công việc", "仕事" },
            new[] { "School", "school", "trường học", "学校" },
            new[] { "Culture", "culture", "văn hóa", "文化" },
            new[] { "Environment", "environment", "môi trường", "環境" },
            new[] { "Daily life", "daily", "đời sống", "生活" }
        })
        {
            if (group.Skip(1).Any(t.Contains))
                return group[0];
        }

        return "Other";
    }

    public static int Count(int level, string kind) => (level, kind) switch
    {
        ( >= 1 and <= 5, "short") => 1,
        (4 or 5, "medium") => 2,
        ( >= 1 and <= 3, "medium") => 3,
        (1 or 3, "long") => 4,
        (2, "thematic") => 3,
        (1, "thematic") => 4,
        (2, "integrated") => 2,
        (1, "integrated") => 3,
        _ => throw new ArgumentException("Unsupported level or reading type.")
    };

    public static int Length(int level, string kind) => kind switch
    {
        "short" => level switch
        {
            5 => 80,
            4 => 150,
            3 => 180,
            _ => 200
        },
        "medium" => level switch
        {
            5 => 250,
            4 => 450,
            3 => 350,
            2 => 500,
            _ => 500
        },
        "long" => level == 3 ? 550 : 1000,
        "thematic" => level == 2 ? 900 : 1000,
        "integrated" => 600,
        _ => 200
    };

    public static (int Paragraphs, int SentencesPerParagraph) SentencePlan(int level, string kind) => kind switch
    {
        "short" => level >= 4 ? (1, 4) : (2, 3),
        "medium" => level >= 4 ? (3, 4) : (3, 4),
        "long" => level == 3 ? (4, 4) : (5, 5),
        "thematic" => (5, 4),
        "integrated" => (4, 4),
        _ => (2, 3)
    };

    public static string? RetryLengthFeedback(string error, int level, string kind) =>
        RetryValidationFeedback(error, level, kind);

    public static string? RetryValidationFeedback(string error, int level, string kind)
    {
        if (string.IsNullOrWhiteSpace(error))
            return null;
        var clean = error.StartsWith("Invalid provider content: ", StringComparison.Ordinal)
            ? error["Invalid provider content: ".Length..]
            : error;

        var lengthMatch = Regex.Match(clean, @"^Passage length (\d+) characters;");
        if (lengthMatch.Success && int.TryParse(lengthMatch.Groups[1].Value, out var actual))
        {
            var target = Length(level, kind);
            var bounds = LengthBounds(target);
            return $"The previous passage contained {actual} non-whitespace Unicode characters; target {target}, accepted {bounds.Min}–{bounds.Max}. {(actual < target ? $"Expand by approximately {target - actual} characters with concrete relevant details and transitions" : $"Shorten by approximately {actual - target} characters while preserving the main argument")}. Ensure the complete JSON (including questions, options and verbatim evidence) matches the revised passage. Do not count questions or explanations toward passage length.";
        }

        var paraMatch = Regex.Match(clean, @"^Document (\d+) has (\d+) paragraphs;");
        if (paraMatch.Success && int.TryParse(paraMatch.Groups[1].Value, out var docIndex) && int.TryParse(paraMatch.Groups[2].Value, out var paraCount))
        {
            var bounds = ParagraphBounds(kind);
            var expected = kind == "integrated" ? "at least 2 paragraphs per document" : $"{bounds.Min}–{bounds.Max} paragraphs";
            return $"Document {docIndex} had {paraCount} paragraph(s); required {expected}. Separate every paragraph using an explicit blank line (\\n\\n) inside the document string.";
        }

        var docMatch = Regex.Match(clean, @"^Expected (\d+) document\(s\); received (\d+)\.");
        if (docMatch.Success && int.TryParse(docMatch.Groups[1].Value, out var expectedDocs))
            return $"The passages array must contain exactly {expectedDocs} document string(s). Do not split paragraphs into extra array items; use \\n\\n inside each document string.";

        if (clean.StartsWith("Incorrect question count.", StringComparison.Ordinal))
            return $"Output exactly {Count(level, kind)} question(s) in the questions array.";

        var evMatch = Regex.Match(clean, @"^Question (\d+) evidence does not match");
        if (evMatch.Success && int.TryParse(evMatch.Groups[1].Value, out var qNum))
            return $"Question {qNum} evidence did not appear verbatim in a single passage. Copy one exact continuous sentence or clause directly from ONE passage without paraphrasing, adding quotes/ellipses, or combining fragments from Document A and Document B.";

        var optMatch = Regex.Match(clean, @"^Question (\d+) must have 4 distinct");
        if (optMatch.Success && int.TryParse(optMatch.Groups[1].Value, out var optQ))
            return $"Question {optQ} must provide 4 distinct, non-empty Japanese options.";

        var idxMatch = Regex.Match(clean, @"^Question (\d+) correct index");
        if (idxMatch.Success && int.TryParse(idxMatch.Groups[1].Value, out var idxQ))
            return $"Question {idxQ} must set correct to a zero-based integer between 0 and 3.";

        if (Regex.IsMatch(clean, @"^Question \d+ (prompt is empty|is missing an explanation)\."))
            return "Every question must include a non-empty prompt, 4 distinct options, a valid correct index (0–3), concise Vietnamese/English explanations, and verbatim evidence from one passage.";

        if (clean.StartsWith("Passage text is missing.", StringComparison.Ordinal))
            return "Provide non-empty Japanese passage text in the passages array.";

        return null;
    }

    public static int RetryLimit(int configured) => Math.Clamp(configured, 0, 1);
    public static string NormalizeNewlines(string text) => text.Replace("\r\n", "\n").Replace('\r', '\n');

    public static string NormalizeWhitespace(string text)
    {
        var result = new StringBuilder();
        foreach (var rune in NormalizeNewlines(text).EnumerateRunes())
            if (!Rune.IsWhiteSpace(rune))
                result.Append(rune.ToString());
        return result.ToString();
    }

    public static int CharacterCount(string text) => NormalizeWhitespace(text).EnumerateRunes().Count();

    public static (int Min, int Max) LengthBounds(int target) =>
        ((int)Math.Round(target * 0.75, MidpointRounding.AwayFromZero), (int)Math.Round(target * 1.35, MidpointRounding.AwayFromZero));

    public static string[] Paragraphs(string text) =>
        Regex.Split(NormalizeNewlines(text), @"\n[^\S\n]*\n").Select(x => x.Trim()).Where(x => x.Length > 0).ToArray();

    public static (int Min, int Max) ParagraphBounds(string kind) => kind switch
    {
        "short" => (1, 3),
        "medium" => (1, 5),
        "long" or "thematic" => (3, 7),
        "integrated" => (2, int.MaxValue),
        _ => throw new ArgumentException("Unsupported reading type.")
    };

    public static string NormalizePassageParagraphs(string text, string kind)
    {
        var bounds = ParagraphBounds(kind);
        var blocks = Paragraphs(text);
        if (blocks.Length >= bounds.Min && blocks.Length <= bounds.Max)
            return string.Join("\n\n", blocks);

        if (blocks.Length < bounds.Min)
        {
            var singleLines = NormalizeNewlines(text)
                .Split('\n')
                .Select(x => x.Trim())
                .Where(x => x.Length > 0)
                .ToArray();
            if (singleLines.Length >= bounds.Min && singleLines.Length <= bounds.Max)
                return string.Join("\n\n", singleLines);
        }

        return text;
    }

    public static bool EvidenceMatches(string[] passages, string evidence)
    {
        var needle = NormalizeWhitespace(evidence);
        return needle.Length > 0 && passages.Any(p => NormalizeWhitespace(p).Contains(needle, StringComparison.Ordinal));
    }

    private static bool IsIgnorablePunctuation(Rune r) =>
        r.Value is '、' or '。' or '，' or '．' or '！' or '？' or '「' or '」' or '『' or '』'
            or '・' or '：' or '；' or '（' or '）' or '(' or ')' or '"' or '\'' or '“' or '”'
            or '‘' or '’' or '…' or '.' or ',' or '!' or '?' or ';' or ':' or '-' or '–' or '—' or '〜' or '～';

    private static string StripOuterWrappers(string value)
    {
        var s = value.Trim();
        while (s.Length >= 2)
        {
            if ((s[0] == '「' && s[^1] == '」') || (s[0] == '『' && s[^1] == '』') ||
                (s[0] == '"' && s[^1] == '"') || (s[0] == '\'' && s[^1] == '\'') ||
                (s[0] == '（' && s[^1] == '）') || (s[0] == '(' && s[^1] == ')'))
            {
                s = s[1..^1].Trim();
                continue;
            }

            if (s.StartsWith("...", StringComparison.Ordinal)) { s = s[3..].Trim(); continue; }
            if (s.EndsWith("...", StringComparison.Ordinal)) { s = s[..^3].Trim(); continue; }
            if (s[0] == '…') { s = s[1..].Trim(); continue; }
            if (s[^1] == '…') { s = s[..^1].Trim(); continue; }
            break;
        }

        return s;
    }

    private static string? TryMatchExactSlice(string passage, string candidate)
    {
        var needle = NormalizeWhitespace(candidate);
        if (needle.Length == 0)
            return null;
        var norm = new StringBuilder();
        var starts = new List<int>();
        var ends = new List<int>();
        for (var i = 0; i < passage.Length;)
        {
            var rune = Rune.GetRuneAt(passage, i);
            var len = rune.Utf16SequenceLength;
            if (!Rune.IsWhiteSpace(rune))
            {
                norm.Append(rune.ToString());
                for (var k = 0; k < len; k++)
                {
                    starts.Add(i);
                    ends.Add(i + len);
                }
            }

            i += len;
        }

        var idx = norm.ToString().IndexOf(needle, StringComparison.Ordinal);
        if (idx < 0)
            return null;
        return passage[starts[idx]..ends[idx + needle.Length - 1]].Trim();
    }

    private static string? TryMatchPunctuationTolerantSlice(string passage, string candidate)
    {
        var candCore = new StringBuilder();
        var candRunes = 0;
        foreach (var rune in NormalizeNewlines(candidate).EnumerateRunes())
        {
            if (!Rune.IsWhiteSpace(rune) && !IsIgnorablePunctuation(rune))
            {
                candCore.Append(rune.ToString());
                candRunes++;
            }
        }

        if (candRunes < 8)
            return null;
        var needle = candCore.ToString();

        var passCore = new StringBuilder();
        var starts = new List<int>();
        var ends = new List<int>();
        for (var i = 0; i < passage.Length;)
        {
            var rune = Rune.GetRuneAt(passage, i);
            var len = rune.Utf16SequenceLength;
            if (!Rune.IsWhiteSpace(rune) && !IsIgnorablePunctuation(rune))
            {
                passCore.Append(rune.ToString());
                for (var k = 0; k < len; k++)
                {
                    starts.Add(i);
                    ends.Add(i + len);
                }
            }

            i += len;
        }

        var idx = passCore.ToString().IndexOf(needle, StringComparison.Ordinal);
        if (idx < 0)
            return null;
        var end = ends[idx + needle.Length - 1];
        var trimmedCandidate = candidate.TrimEnd();
        if (end < passage.Length && trimmedCandidate.Length > 0 && passage[end] == trimmedCandidate[^1] && trimmedCandidate[^1] is '。' or '！' or '？')
            end++;
        var slice = passage[starts[idx]..end].Trim();
        return slice.Length <= candidate.Length * 2 + 12 ? slice : null;
    }

    public static string? TryAlignEvidence(string[] passages, string evidence)
    {
        if (string.IsNullOrWhiteSpace(evidence))
            return null;

        // Tier 1: exact whitespace-normalized match preserves original string verbatim.
        if (EvidenceMatches(passages, evidence))
            return evidence;

        // Tier 2: stripped outer quotation / ellipsis wrappers.
        var stripped = StripOuterWrappers(evidence);
        if (stripped.Length > 0 && stripped != evidence)
        {
            foreach (var p in passages)
            {
                var exact = TryMatchExactSlice(p, stripped);
                if (exact is not null)
                    return exact;
            }
        }

        // Tier 3: punctuation-tolerant match for substantial quotes (>= 8 core chars) inside a single passage.
        foreach (var p in passages)
        {
            var fuzzy = TryMatchPunctuationTolerantSlice(p, stripped.Length > 0 ? stripped : evidence);
            if (fuzzy is not null)
                return fuzzy;
        }

        // Tier 4: ellipsis-abbreviated quote — take longest segment (>= 8 core chars) inside a single passage.
        if (evidence.Contains('…') || evidence.Contains("...", StringComparison.Ordinal) || evidence.Contains("・・・", StringComparison.Ordinal))
        {
            var parts = Regex.Split(evidence, @"…|\.\.\.|・・・")
                .Select(StripOuterWrappers)
                .Where(x => x.Length > 0)
                .OrderByDescending(x => x.Length);
            foreach (var part in parts)
            {
                foreach (var p in passages)
                {
                    var exact = TryMatchExactSlice(p, part);
                    if (exact is not null && CharacterCount(exact) >= 8)
                        return exact;
                    var fuzzy = TryMatchPunctuationTolerantSlice(p, part);
                    if (fuzzy is not null)
                        return fuzzy;
                }
            }
        }

        return null;
    }

    public static DateOnly Day(DateTimeOffset now) => DateOnly.FromDateTime(now.ToOffset(TimeSpan.FromHours(7)).DateTime);

    public static (string Title, string[] Passages) ValidatePassages(string? title, string[]? passages, int level, string kind)
    {
        Count(level, kind);
        var length = Length(level, kind);
        if (passages is null || passages.Length == 0 || passages.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("Passage text is missing.");

        // Some models return each paragraph as an array item. A non-integrated task is still one document.
        if (kind != "integrated" && passages.Length > 1)
            passages = [string.Join("\n\n", passages)];

        if (passages.Length != (kind == "integrated" ? 2 : 1))
            throw new ArgumentException($"Expected {(kind == "integrated" ? 2 : 1)} document(s); received {passages.Length}.");

        var normalized = passages.Select(p => NormalizePassageParagraphs(p, kind)).ToArray();

        var actual = normalized.Sum(CharacterCount);
        var bounds = LengthBounds(length);
        if (actual < bounds.Min || actual > bounds.Max)
            throw new ArgumentException($"Passage length {actual} characters; expected {bounds.Min}–{bounds.Max} for N{level}/{kind}.");

        var paragraphs = ParagraphBounds(kind);
        for (var index = 0; index < normalized.Length; index++)
        {
            var number = Paragraphs(normalized[index]).Length;
            if (number < paragraphs.Min || number > paragraphs.Max)
                throw new ArgumentException($"Document {index + 1} has {number} paragraphs; expected {(kind == "integrated" ? "at least 2" : $"{paragraphs.Min}–{paragraphs.Max}")} for {kind}.");
        }

        return (string.IsNullOrWhiteSpace(title) ? $"N{level} · {kind}" : title.Trim(), normalized);
    }

    public static DokkaiQuestion[] ValidateQuestions(string[] passages, DokkaiQuestion[]? questions, int level, string kind)
    {
        var count = Count(level, kind);
        if (questions is null || questions.Length != count)
            throw new ArgumentException("Incorrect question count.");

        var result = new DokkaiQuestion[questions.Length];
        for (var i = 0; i < questions.Length; i++)
        {
            var q = questions[i];
            if (q is null || string.IsNullOrWhiteSpace(q.Prompt))
                throw new ArgumentException($"Question {i + 1} prompt is empty.");
            if (q.Options is null || q.Options.Length != 4 || q.Options.Any(string.IsNullOrWhiteSpace) || q.Options.Select(x => x.Trim()).Distinct().Count() != 4)
                throw new ArgumentException($"Question {i + 1} must have 4 distinct non-empty options.");
            if (q.Correct < 0 || q.Correct > 3)
                throw new ArgumentException($"Question {i + 1} correct index {q.Correct} is out of range (0–3).");
            if (string.IsNullOrWhiteSpace(q.ExplanationVi) && string.IsNullOrWhiteSpace(q.ExplanationEn))
                throw new ArgumentException($"Question {i + 1} is missing an explanation.");
            var aligned = TryAlignEvidence(passages, q.Evidence);
            if (aligned is null)
                throw new ArgumentException($"Question {i + 1} evidence does not match any single passage verbatim.");
            result[i] = aligned == q.Evidence ? q : q with { Evidence = aligned };
        }

        return result;
    }

    public static DokkaiContent Validate(DokkaiContent c, int level, string kind)
    {
        var (title, passages) = ValidatePassages(c.Title, c.Passages, level, kind);
        var questions = ValidateQuestions(passages, c.Questions, level, kind);
        return new DokkaiContent(title, passages, questions);
    }
}
