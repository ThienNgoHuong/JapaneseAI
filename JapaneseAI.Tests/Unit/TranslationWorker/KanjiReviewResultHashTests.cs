
using System.Text;
using JapaneseAI.TranslationWorker.Models;
using JapaneseAI.TranslationWorker.Services;
using Xunit;

namespace JapaneseAI.TranslationWorker.Tests;

[Trait("Category","Unit")]
public sealed class KanjiReviewResultHashTests
{
    private static KanjiReviewResult CreateReview() => new()
    {
        KanjiId = 1,
        IsApproved = false,
        Reason = "Thiếu giải thích hậu tố -ous.",
        SuggestedMeanings = new List<string>
        {
            "hậu tố tạo tính từ",
            "mang tính chất"
        }
    };

    [Fact]
    public void Hash_HasValidSha256Format()
    {
        var hash = KanjiReviewResultHashHelper.Compute(
            CreateReview());

        Assert.Equal(64, hash.Length);
        Assert.Matches("^[0-9a-f]{64}$", hash);
    }

    [Fact]
    public void SameReview_ProducesSameHash()
    {
        Assert.Equal(
            KanjiReviewResultHashHelper.Compute(CreateReview()),
            KanjiReviewResultHashHelper.Compute(CreateReview()));
    }

    [Fact]
    public void Whitespace_IsNormalized()
    {
        var changed = CreateReview();
        changed.Reason = "  Thiếu giải thích hậu tố -ous.  ";
        changed.SuggestedMeanings[0] =
            "  hậu tố tạo tính từ  ";

        Assert.Equal(
            KanjiReviewResultHashHelper.Compute(CreateReview()),
            KanjiReviewResultHashHelper.Compute(changed));
    }

    [Fact]
    public void Unicode_IsNormalized()
    {
        var changed = CreateReview();

        changed.Reason =
            changed.Reason.Normalize(NormalizationForm.FormD);

        changed.SuggestedMeanings[0] =
            changed.SuggestedMeanings[0]
                .Normalize(NormalizationForm.FormD);

        Assert.Equal(
            KanjiReviewResultHashHelper.Compute(CreateReview()),
            KanjiReviewResultHashHelper.Compute(changed));
    }

    [Fact]
    public void ChangingKanjiId_ChangesHash()
    {
        var changed = CreateReview();
        changed.KanjiId = 6;

        AssertHashChanged(changed);
    }

    [Fact]
    public void ChangingApproval_ChangesHash()
    {
        var changed = CreateReview();
        changed.IsApproved = true;

        AssertHashChanged(changed);
    }

    [Fact]
    public void ChangingReason_ChangesHash()
    {
        var changed = CreateReview();
        changed.Reason = "Bản dịch chính xác.";

        AssertHashChanged(changed);
    }

    [Fact]
    public void ChangingSuggestion_ChangesHash()
    {
        var changed = CreateReview();
        changed.SuggestedMeanings[0] = "cách giải thích khác";

        AssertHashChanged(changed);
    }

    [Fact]
    public void ReorderingSuggestions_ChangesHash()
    {
        var changed = CreateReview();
        changed.SuggestedMeanings.Reverse();

        AssertHashChanged(changed);
    }

    [Fact]
    public void RemovingSuggestion_ChangesHash()
    {
        var changed = CreateReview();
        changed.SuggestedMeanings.RemoveAt(0);

        AssertHashChanged(changed);
    }

    [Fact]
    public void AddingSuggestion_ChangesHash()
    {
        var changed = CreateReview();
        changed.SuggestedMeanings.Add("giải thích bổ sung");

        AssertHashChanged(changed);
    }

    [Fact]
    public void Hash_IsStableAcrossCalls()
    {
        var review = CreateReview();

        var first = KanjiReviewResultHashHelper.Compute(review);
        var second = KanjiReviewResultHashHelper.Compute(review);

        Assert.Equal(first, second);
    }

    private static void AssertHashChanged(
        KanjiReviewResult changed)
    {
        Assert.NotEqual(
            KanjiReviewResultHashHelper.Compute(CreateReview()),
            KanjiReviewResultHashHelper.Compute(changed));
    }
}
