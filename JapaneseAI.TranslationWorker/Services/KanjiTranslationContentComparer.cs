
using System.Text;
using System.Text.Json;

namespace JapaneseAI.TranslationWorker.Services;

public static class KanjiTranslationContentComparer
{
    public static bool Matches(
        string? translationJson,
        IEnumerable<string> reviewedMeanings)
    {
        if (string.IsNullOrWhiteSpace(translationJson))
            return false;

        if (reviewedMeanings is null)
            return false;

        try
        {
            var savedMeanings =
                JsonSerializer.Deserialize<List<string>>(
                    translationJson);

            if (savedMeanings is null)
                return false;

            var reviewed = reviewedMeanings.ToList();

            if (savedMeanings.Count == 0 ||
                savedMeanings.Count != reviewed.Count)
            {
                return false;
            }

            for (var i = 0; i < savedMeanings.Count; i++)
            {
                var saved = Normalize(savedMeanings[i]);
                var current = Normalize(reviewed[i]);

                if (!string.Equals(
                    saved,
                    current,
                    StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string Normalize(string? value)
    {
        return (value ?? string.Empty)
            .Trim()
            .Normalize(NormalizationForm.FormC);
    }
}
