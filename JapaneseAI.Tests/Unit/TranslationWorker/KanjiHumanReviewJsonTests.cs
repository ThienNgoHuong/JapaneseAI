
using JapaneseAI.DAL.Entities;
using JapaneseAI.TranslationWorker.Models;
using JapaneseAI.TranslationWorker.Services;
using Xunit;

namespace JapaneseAI.TranslationWorker.Tests;

[Trait("Category","Unit")]
public sealed class KanjiHumanReviewJsonTests
{
    private static readonly List<string> English = new()
    {
        "Asia", "rank next", "come after", "-ous"
    };

    private static readonly List<string> Vietnamese = new()
    {
        "châu Á", "hạng nhì", "đứng sau"
    };

    private static string SourceHash =>
        KanjiReviewHashHelper.Compute(
            "亜", English, Vietnamese);

    private static KanjiHumanReviewDecision CreateDecision() => new()
    {
        KanjiId = 1,
        Kanji = "亜",
        Decision = "NeedsCorrection",
        ReviewerNote = "Thiếu giải thích hậu tố -ous.",
        CorrectedMeanings = new List<string>
        {
            "châu Á", "hạng nhì", "đứng sau", "hậu tố -ous"
        },
        SourceHash = SourceHash,
        DecidedAtUtc = DateTime.UtcNow
    };

    private static KanjiBatchReviewReportItem CreateReport() => new()
    {
        KanjiId = 1,
        Kanji = "亜",
        EnglishMeanings = English.ToList(),
        VietnameseMeanings = Vietnamese.ToList(),
        AIQualityStatus = "NeedsReview",
        IsAIApproved = false,
        SourceHash = SourceHash,
        AuditMatched = true,
        SaverDryRunAccepted = true,
        TransactionCheckPassed = true
    };

    private static AITranslationRecord CreateAudit(string? json) => new()
    {
        Id = 2,
        EntityType = "Kanji",
        EntityId = 1,
        TargetLanguage = "vie",
        Status = "Completed",
        ReviewStatus = "PendingReview",
        AIQualityStatus = "NeedsReview",
        AIReviewSourceHash = SourceHash,
        AIReviewJson = "{\"test\":true}",
        AIReviewedAt = DateTime.UtcNow,
        TranslationJson = json
    };

    [Theory]
    [InlineData(
        "Matching JSON",
        "[\"châu Á\",\"hạng nhì\",\"đứng sau\"]",
        true)]
    [InlineData(
        "Changed meaning",
        "[\"châu Á\",\"nghĩa khác\",\"đứng sau\"]",
        false)]
    [InlineData(
        "Changed order",
        "[\"hạng nhì\",\"châu Á\",\"đứng sau\"]",
        false)]
    [InlineData(
        "Invalid JSON",
        "{invalid-json",
        false)]
    [InlineData(
        "Empty meanings",
        "[]",
        false)]
    [InlineData(
        "Blank meaning",
        "[\"châu Á\",\" \",\"đứng sau\"]",
        false)]
    [InlineData(
        "Missing JSON",
        null,
        false)]
    public void TranslationJson_IsValidated(
        string name,
        string? json,
        bool expectedValid)
    {
        var errors = KanjiHumanReviewAuditValidator.Validate(
            CreateDecision(),
            CreateReport(),
            CreateAudit(json));

        var actualValid = errors.Count == 0;

        Assert.True(
            actualValid == expectedValid,
            $"{name}: expectedValid={expectedValid}; " +
            $"errors={string.Join(" | ", errors)}");
    }
}
