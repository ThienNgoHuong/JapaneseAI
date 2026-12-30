using System.Net;
using System.Text.Json;
using JapaneseAI.DAL.Entities;
using JapaneseAI.TranslationWorker.Services;

namespace JapaneseAI.TranslationWorker.Tests;
[Trait("Category", "Unit")]
public class VocabularyTranslationTests
{
    private static VocabularySense Sense() => new()
    {
        Id = 12,
        VocabularyId = 4,
        Meaning = "fallback",
        Language = "eng",
        Vocabulary = new Vocabulary
        {
            Id = 4,
            Word = "銀行",
            Reading = "ぎんこう"
        },
        Glosses = [new()
        {
            Id = 1,
            Language = "eng",
            Meaning = "bank",
            SortOrder = 0
        }

        ]
    };
    [Fact]
    public void ExistingVietnameseIsNeverOverwritten()
    {
        var sense = Sense();
        sense.Glosses.Add(new()
        {
            Language = "vie",
            Meaning = "ngân hàng"
        });
        Assert.Null(VocabularyTranslationPolicy.Source(sense));
    }

    [Fact]
    public void MissingEnglishDoesNotInventSource()
    {
        var sense = Sense();
        sense.Glosses.Clear();
        sense.Meaning = "";
        Assert.Null(VocabularyTranslationPolicy.Source(sense));
    }

    [Fact]
    public void LegacyEnglishMeaningIsSupported()
    {
        var sense = Sense();
        sense.Glosses.Clear();
        Assert.Equal(new[] { "fallback" }, VocabularyTranslationPolicy.Source(sense)!.EnglishMeanings);
    }

    [Fact]
    public void PunctuationOnlySourceIsSkipped()
    {
        var sense = Sense();
        sense.Glosses.Single().Meaning = "*";
        Assert.Null(VocabularyTranslationPolicy.Source(sense));
    }

    [Fact]
    public void SourceHashIncludesReadingAndSenseIdentity()
    {
        var source = VocabularyTranslationPolicy.Source(Sense())!;
        var hash = VocabularyTranslationPolicy.Hash(source);
        Assert.NotEqual(hash, VocabularyTranslationPolicy.Hash(source with
        {
            SenseId = 13
        }));
        Assert.NotEqual(hash, VocabularyTranslationPolicy.Hash(source with
        {
            Reading = "changed"
        }));
        Assert.NotEqual(hash, VocabularyTranslationPolicy.Hash(source with
        {
            EnglishMeanings = ["river bank"]
        }));
        Assert.Equal(hash, VocabularyTranslationPolicy.Hash(source));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("bad\nvalue")]
    [InlineData("kho?ng")]
    [InlineData("??n ??")]
    [InlineData("bad\ufffdvalue")]
    [InlineData("dấu lặp 濁")]
    [InlineData("かな")]
    public void InvalidTranslationIsRejected(string text) => Assert.Throws<InvalidDataException>(() => VocabularyTranslationPolicy.Validate([text]));
    [Fact]
    public void EmptyAndOversizedTranslationsAreRejected()
    {
        Assert.Throws<InvalidDataException>(() => VocabularyTranslationPolicy.Validate([]));
        Assert.Throws<InvalidDataException>(() => VocabularyTranslationPolicy.Validate([new string('x', 1001)]));
    }

    [Fact]
    public void MeaningsAreTrimmedAndDeduplicated() =>
        Assert.Equal(new[] { "ngân hàng" }, VocabularyTranslationPolicy.Validate([" ngân hàng ", "ngân hàng"]));
    [Fact]
    public async Task GeminiResponseIsValidatedAndKeyStaysInHeader()
    {
        var handler = new FakeHandler();
        using var http = new HttpClient(handler);
        var result = await VocabularyTranslationCommand.TranslateSenseAsync(http, "test-key", "test-model", VocabularyTranslationPolicy.Source(Sense())!, default);
        Assert.Equal(new[] { "ngân hàng" }, result);
        Assert.DoesNotContain("test-key", handler.Url!);
        Assert.Equal("test-key", handler.Key);
        Assert.Contains("bank", handler.Body);
    }

    private sealed class FakeHandler : HttpMessageHandler
    {
        public string? Url, Key, Body;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Url = request.RequestUri!.ToString();
            Key = request.Headers.GetValues("x-goog-api-key").Single();
            Body = await request.Content!.ReadAsStringAsync(token);
            return new(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(new
                {
                    candidates = new[] { new { finishReason = "STOP", content = new { parts = new[] { new { text = JsonSerializer.Serialize(new { results = new[] { new { senseId = 12, vietnameseMeanings = new[] { "ngân hàng" } } } }) } } } } }
                }))
            };
        }
    }
}
