using System.Text;
using System.Text.RegularExpressions;

namespace JapaneseAI.BLL.Services;

public static class JapaneseIndexParser
{
    public record ParsedToken(string BaseForm, string? Reading, string? SurfaceForm, string? SenseNumber, string RawToken);

    public static List<ParsedToken> Parse(string indexText)
    {
        var results = new List<ParsedToken>();

        foreach (var raw in indexText.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var token = ParseToken(raw);

            if (token != null)
                results.Add(token);
        }

        return results;
    }

    private static ParsedToken? ParseToken(string raw)
    {
        var normalized = raw.Normalize(NormalizationForm.FormC);

        // BaseForm nằm trước ký hiệu đầu tiên.
        var specialIndex = normalized.IndexOfAny(new[] { '(', '[', '{', '~' });

        var baseForm = specialIndex >= 0
            ? normalized[..specialIndex]
            : normalized;

        if (string.IsNullOrWhiteSpace(baseForm))
            return null;

        // Chỉ lấy ngoặc tròn nếu đó là cách đọc,
        // không lấy dạng (#2028930).
        var readingMatch = Regex.Match(
            normalized,
            @"\((?!#)([^()]*)\)");

        var senseMatch = Regex.Match(
            normalized,
            @"\[([^\]]+)\]");

        var surfaceMatch = Regex.Match(
            normalized,
            @"\{([^{}]*)\}");

        return new ParsedToken(
            BaseForm: baseForm,
            Reading: readingMatch.Success
                ? readingMatch.Groups[1].Value
                : null,
            SurfaceForm: surfaceMatch.Success
                ? surfaceMatch.Groups[1].Value
                : null,
            SenseNumber: senseMatch.Success
                ? senseMatch.Groups[1].Value
                : null,
            RawToken: normalized
        );
    }
}