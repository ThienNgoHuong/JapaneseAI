using System.Text.Json;
using JapaneseAI.DAL.Entities;
using JapaneseAI.BLL.Translation.Models;

namespace JapaneseAI.BLL.Translation.Services;
internal static class KanjiPersistedReviewReportReader
{
    internal static KanjiBatchReviewReportItem? Read(AITranslationRecord? audit)
    {
        if (audit is null || string.IsNullOrWhiteSpace(audit.AIReviewJson) || string.IsNullOrWhiteSpace(audit.AIReviewSourceHash))
            return null;
        try
        {
            var record = JsonSerializer.Deserialize<KanjiQualityReviewRecord>(audit.AIReviewJson);
            if (record is null)
                return null;
            return new KanjiBatchReviewReportItem
            {
                KanjiId = record.KanjiId,
                Kanji = record.Kanji,
                EnglishMeanings = record.EnglishMeanings,
                VietnameseMeanings = record.VietnameseMeanings,
                AIQualityStatus = audit.AIQualityStatus,
                IsAIApproved = record.IsAIApproved,
                ReviewReason = record.ReviewReason,
                SuggestedMeanings = record.SuggestedMeanings,
                QualityWarnings = record.QualityWarnings,
                ReviewError = record.ReviewError,
                SourceHash = audit.AIReviewSourceHash,
                FromPersistedEvidence = true
            };
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
