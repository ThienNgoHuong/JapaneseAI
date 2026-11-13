
using JapaneseAI.TranslationWorker.Models;

namespace JapaneseAI.TranslationWorker.Services;

public sealed class KanjiTranslationQualityValidator
{
    public List<string> Validate(
        string englishMeanings,
        List<string> vietnameseMeanings,
        KanjiReviewResult review)
    {
        var warnings = new List<string>();

        if (vietnameseMeanings == null ||
            vietnameseMeanings.Count == 0)
        {
            warnings.Add("Không có nghĩa tiếng Việt.");
            return warnings;
        }

        foreach (var meaning in vietnameseMeanings)
        {
            if (string.IsNullOrWhiteSpace(meaning))
            {
                warnings.Add("Có nghĩa tiếng Việt rỗng.");
                continue;
            }

            if (meaning.Length > 500)
            {
                warnings.Add("Nghĩa tiếng Việt vượt quá 500 ký tự.");
            }
        }

        var duplicates = vietnameseMeanings
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .GroupBy(x => x.Trim(), StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();

        if (duplicates.Count > 0)
        {
            warnings.Add(
                $"Có nghĩa trùng lặp: {string.Join(", ", duplicates)}");
        }

        if (!review.IsApproved)
        {
            warnings.Add(
                $"AI Reviewer không chấp nhận: {review.Reason}");
        }

        // Tên thực vật là nhóm thuật ngữ cần kiểm tra kỹ hơn.
        var botanicalKeywords = new[]
        {
            "hollyhock",
            "madder",
            "plant",
            "flower",
            "tree"
        };

        if (botanicalKeywords.Any(x =>
            englishMeanings.Contains(
                x,
                StringComparison.OrdinalIgnoreCase)))
        {
            warnings.Add(
                "Có thuật ngữ thực vật: cần đối chiếu nguồn từ điển.");
        }

        return warnings;
    }
}
