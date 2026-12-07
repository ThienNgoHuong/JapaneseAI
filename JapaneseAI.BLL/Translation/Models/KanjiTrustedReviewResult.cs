
namespace JapaneseAI.BLL.Translation.Models;

public sealed class KanjiTrustedReviewResult
{
    public KanjiReviewResult Review { get; init; } = null!;

    public KanjiAIReviewProvenance Provenance { get; init; } = null!;
}
