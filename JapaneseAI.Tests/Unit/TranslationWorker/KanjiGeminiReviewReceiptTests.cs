using System.Net;
using System.Text;
using System.Text.Json;
using JapaneseAI.TranslationWorker.Models;
using JapaneseAI.TranslationWorker.Services;
using Xunit;

namespace JapaneseAI.TranslationWorker.Tests;

[Trait("Category","Unit")]
public sealed class KanjiGeminiReviewReceiptTests
{
    private const string Kanji = "愛";
    private const string English = "love; affection; favourite";

    private static List<string> Vietnamese() => new()
    {
        "yêu", "tình yêu", "tình cảm", "ưa thích"
    };

    private sealed class FakeHandler : HttpMessageHandler
    {
        private readonly string _body;

        public int Calls { get; private set; }

        public FakeHandler(string body)
        {
            _body = body;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Calls++;

            return Task.FromResult(new HttpResponseMessage(
                HttpStatusCode.OK)
            {
                Content = new StringContent(
                    _body,
                    Encoding.UTF8,
                    "application/json")
            });
        }
    }

    private static string GeminiBody(
        int kanjiId = 6,
        string reason = "Các nghĩa tiếng Việt phù hợp.")
    {
        var response = JsonSerializer.Serialize(new
        {
            KanjiId = kanjiId,
            IsApproved = true,
            Reason = reason,
            SuggestedMeanings = Array.Empty<string>()
        });

        return JsonSerializer.Serialize(new
        {
            candidates = new[]
            {
                new
                {
                    content = new
                    {
                        parts = new[]
                        {
                            new { text = response }
                        }
                    }
                }
            }
        });
    }

    private static async Task<KanjiGeminiReviewReceipt> IssueAsync(
        int responseKanjiId = 6)
    {
        using var client = new HttpClient(
            new FakeHandler(GeminiBody(responseKanjiId)));

        var reviewer = new KanjiTranslationReviewer(
            client,
            "fake-key-only",
            "gemini-fake-test");

        return await reviewer.ReviewWithReceiptAsync(
            6,
            Kanji,
            English,
            Vietnamese());
    }

    private static List<string> Validate(
        KanjiGeminiReviewReceipt receipt,
        int kanjiId = 6,
        string kanji = Kanji,
        string english = English,
        List<string>? vietnamese = null)
    {
        return KanjiGeminiReviewReceiptValidator.Validate(
            receipt,
            kanjiId,
            kanji,
            english,
            vietnamese ?? Vietnamese());
    }

    [Fact]
    public async Task ValidHttpPipeline_IssuesValidReceipt()
    {
        var receipt = await IssueAsync();

        Assert.Equal(6, receipt.KanjiId);
        Assert.Empty(Validate(receipt));
        Assert.Equal(64, receipt.InputHash.Length);
        Assert.Equal(64, receipt.ReviewHash.Length);
    }

    [Fact]
    public void Receipt_HasNoPublicConstructor()
    {
        Assert.Empty(
            typeof(KanjiGeminiReviewReceipt).GetConstructors());
    }

    [Fact]
    public async Task RecordMustMatchIssuedSourceAndReview()
    {
        using var client = new HttpClient(new FakeHandler(GeminiBody()));
        var reviewer = new KanjiTranslationReviewer(client, "fake-key-only", "gemini-fake-test");
        var record = new KanjiQualityReviewRecord
        {
            KanjiId = 6,
            Kanji = Kanji,
            EnglishMeanings = new() { "love", "affection", "favourite" },
            VietnameseMeanings = Vietnamese(),
            AIQualityStatus = "Approved",
            IsAIApproved = true,
            ReviewReason = "Các nghĩa tiếng Việt phù hợp."
        };

        var receipt = await reviewer.ReviewWithReceiptAsync(
            record.KanjiId, record.Kanji, record.EnglishMeanings, record.VietnameseMeanings);

        Assert.True(KanjiGeminiReviewReceiptValidator.MatchesRecord(receipt, record));

        // Same Gemini prompt text, different dictionary meaning boundaries.
        record.EnglishMeanings = new() { "love; affection", "favourite" };
        Assert.False(KanjiGeminiReviewReceiptValidator.MatchesRecord(receipt, record));

        record.EnglishMeanings = new() { "love", "affection", "favourite" };
        var reason = record.ReviewReason;
        record.ReviewReason = "Forged review";
        Assert.False(KanjiGeminiReviewReceiptValidator.MatchesRecord(receipt, record));

        record.ReviewReason = reason;
        receipt.TrustedReview.Provenance.ExecutionId = Guid.NewGuid().ToString();
        Assert.False(KanjiGeminiReviewReceiptValidator.MatchesRecord(receipt, record));
    }

    [Fact]
    public async Task DifferentEnglishInput_IsRejected()
    {
        var receipt = await IssueAsync();

        Assert.Contains(
            Validate(receipt, english: "love; modified"),
            e => e.Contains("input hash mismatch"));
    }

    [Fact]
    public async Task DifferentKanji_IsRejected()
    {
        var receipt = await IssueAsync();

        Assert.Contains(
            Validate(receipt, kanji: "亜"),
            e => e.Contains("input hash mismatch"));
    }

    [Fact]
    public async Task ReorderedVietnameseMeanings_AreRejected()
    {
        var receipt = await IssueAsync();
        var changed = Vietnamese();
        changed.Reverse();

        Assert.Contains(
            Validate(receipt, vietnamese: changed),
            e => e.Contains("input hash mismatch"));
    }

    [Fact]
    public async Task ModifiedReview_IsRejected()
    {
        var receipt = await IssueAsync();

        receipt.TrustedReview.Review.Reason = "Đã bị sửa.";

        Assert.Contains(
            Validate(receipt),
            e => e.Contains("review hash mismatch"));
    }

    [Fact]
    public async Task RecalculatedProvenanceHash_DoesNotBypassReceipt()
    {
        var receipt = await IssueAsync();

        receipt.TrustedReview.Review.Reason = "Đã bị sửa.";
        receipt.TrustedReview.Provenance.ReviewResultHash =
            KanjiReviewResultHashHelper.Compute(
                receipt.TrustedReview.Review);

        Assert.Contains(
            Validate(receipt),
            e => e.Contains("Receipt review hash mismatch"));
    }

    [Fact]
    public async Task WrongKanjiIdFromHttp_IsRejected()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => IssueAsync(responseKanjiId: 999));
    }
}
