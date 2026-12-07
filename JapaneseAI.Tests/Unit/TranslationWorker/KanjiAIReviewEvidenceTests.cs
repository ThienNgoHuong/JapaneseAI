using System.Text.Json;
using JapaneseAI.DAL.Entities;
using JapaneseAI.TranslationWorker.Models;
using JapaneseAI.TranslationWorker.Services;
using Xunit;

namespace JapaneseAI.TranslationWorker.Tests;

[Trait("Category","Unit")]
public sealed class KanjiAIReviewEvidenceTests
{
    private static (
        AITranslationRecord Audit,
        KanjiBatchReviewReportItem Report) CreateFixture()
    {
        var english = new List<string>
        {
            "Asia", "rank next", "come after", "-ous"
        };
        var vietnamese = new List<string>
        {
            "châu Á", "hạng nhì", "đứng sau"
        };

        var review = new KanjiQualityReviewRecord
        {
            KanjiId = 1,
            Kanji = "亜",
            EnglishMeanings = english.ToList(),
            VietnameseMeanings = vietnamese.ToList(),
            AIQualityStatus = "NeedsReview",
            IsAIApproved = false,
            ReviewReason = "Thiếu giải thích hậu tố -ous.",
            QualityWarnings = new()
            {
                "English suffix '-ous' has no explicit Vietnamese explanation."
            }
        };

        var payload = KanjiQualityReviewPayloadBuilder.Build(review);

        var report = new KanjiBatchReviewReportItem
        {
            KanjiId = 1,
            Kanji = "亜",
            EnglishMeanings = english,
            VietnameseMeanings = vietnamese,
            AIQualityStatus = "NeedsReview",
            IsAIApproved = false,
            ReviewReason = review.ReviewReason,
            SuggestedMeanings = review.SuggestedMeanings.ToList(),
            QualityWarnings = review.QualityWarnings.ToList(),
            ReviewError = review.ReviewError,
            SourceHash = payload.SourceHash
        };

        var audit = new AITranslationRecord
        {
            Id = 2,
            EntityType = "Kanji",
            EntityId = 1,
            TargetLanguage = "vie",
            Status = "Completed",
            ReviewStatus = "PendingReview",
            AIQualityStatus = payload.Status,
            AIReviewJson = payload.ReviewJson,
            AIReviewedAt = payload.ReviewedAt,
            AIReviewSourceHash = payload.SourceHash
        };

        return (audit, report);
    }

    private static void AssertEvidence(
        Action<AITranslationRecord, KanjiBatchReviewReportItem> modify,
        bool expectedValid)
    {
        var (audit, report) = CreateFixture();
        modify(audit, report);

        var errors = KanjiAIReviewEvidenceValidator.Validate(
            audit, report);

        Assert.True(
            (errors.Count == 0) == expectedValid,
            string.Join(" | ", errors));
    }

    private static void ModifyJson(
        AITranslationRecord audit,
        string property,
        object? replacement)
    {
        var data = JsonSerializer.Deserialize<
            Dictionary<string, JsonElement>>(audit.AIReviewJson!)!;

        data[property] = JsonSerializer.SerializeToElement(replacement);
        audit.AIReviewJson = JsonSerializer.Serialize(data);
    }

    [Fact]
    public void MatchingSyntheticEvidence_IsAccepted()
    {
        AssertEvidence((_, _) => { }, true);
    }

    [Fact]
    public void NotReviewed_IsBlocked()
    {
        AssertEvidence((audit, _) =>
            audit.AIQualityStatus = "NotReviewed", false);
    }

    [Fact]
    public void MissingJson_IsBlocked()
    {
        AssertEvidence((audit, _) =>
            audit.AIReviewJson = null, false);
    }

    [Fact]
    public void InvalidJson_IsBlocked()
    {
        AssertEvidence((audit, _) =>
            audit.AIReviewJson = "{invalid-json", false);
    }

    [Fact]
    public void WrongKanjiId_IsBlocked()
    {
        AssertEvidence((audit, _) =>
            ModifyJson(audit, "KanjiId", 6), false);
    }

    [Fact]
    public void WrongStatus_IsBlocked()
    {
        AssertEvidence((audit, _) =>
            audit.AIQualityStatus = "Approved", false);
    }

    [Fact]
    public void WrongHash_IsBlocked()
    {
        AssertEvidence((audit, _) =>
            audit.AIReviewSourceHash = new string('a', 64), false);
    }

    [Fact]
    public void MissingTimestamp_IsBlocked()
    {
        AssertEvidence((audit, _) =>
            audit.AIReviewedAt = null, false);
    }

    [Fact]
    public void ModifiedEnglish_IsBlocked()
    {
        AssertEvidence((audit, _) =>
            ModifyJson(audit, "EnglishMeanings",
                new[] { "Asia", "modified meaning" }), false);
    }

    [Fact]
    public void ModifiedVietnamese_IsBlocked()
    {
        AssertEvidence((audit, _) =>
            ModifyJson(audit, "VietnameseMeanings",
                new[] { "nghĩa đã bị sửa" }), false);
    }

    [Fact]
    public void ModifiedReason_IsBlocked()
    {
        AssertEvidence((audit, _) =>
            ModifyJson(audit, "ReviewReason",
                "Lý do đã bị thay đổi."), false);
    }

    [Fact]
    public void ModifiedSuggestions_IsBlocked()
    {
        AssertEvidence((audit, _) =>
            ModifyJson(audit, "SuggestedMeanings",
                new[] { "đề xuất không khớp" }), false);
    }

    [Fact]
    public void ModifiedWarnings_IsBlocked()
    {
        AssertEvidence((audit, _) =>
            ModifyJson(audit, "QualityWarnings",
                new[] { "cảnh báo không khớp" }), false);
    }

    [Fact]
    public void ModifiedReviewError_IsBlocked()
    {
        AssertEvidence((audit, _) =>
            ModifyJson(audit, "ReviewError",
                "Lỗi giả lập không khớp."), false);
    }

    [Fact]
    public void MissingEnglishProperty_IsBlocked()
    {
        AssertEvidence((audit, _) =>
        {
            var data = JsonSerializer.Deserialize<
                Dictionary<string, JsonElement>>(audit.AIReviewJson!)!;

            data.Remove("EnglishMeanings");
            audit.AIReviewJson = JsonSerializer.Serialize(data);
        }, false);
    }
}
