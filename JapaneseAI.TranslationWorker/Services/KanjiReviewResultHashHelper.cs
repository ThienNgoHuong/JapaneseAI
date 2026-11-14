
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using JapaneseAI.TranslationWorker.Models;

namespace JapaneseAI.TranslationWorker.Services;

public static class KanjiReviewResultHashHelper
{
    public static string Compute(KanjiReviewResult review)
    {
        ArgumentNullException.ThrowIfNull(review);

        var canonical = new
        {
            Version = 1,
            review.KanjiId,
            review.IsApproved,
            Reason = Normalize(review.Reason),
            SuggestedMeanings =
                (review.SuggestedMeanings ?? new List<string>())
                    .Select(Normalize)
                    .ToArray()
        };

        var json = JsonSerializer.Serialize(canonical);

        var bytes = SHA256.HashData(
            Encoding.UTF8.GetBytes(json));

        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private static string Normalize(string? value)
    {
        return (value ?? string.Empty)
            .Trim()
            .Normalize(NormalizationForm.FormC);
    }
}
