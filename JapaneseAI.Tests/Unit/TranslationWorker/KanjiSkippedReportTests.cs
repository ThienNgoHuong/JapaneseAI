using JapaneseAI.TranslationWorker.Models;
using Xunit;

namespace JapaneseAI.TranslationWorker.Tests;

[Trait("Category","Unit")]
public sealed class KanjiSkippedReportTests
{
    [Fact]
    public void SkippedItems_HaveSafeDefaults()
    {
        var report = new KanjiBatchReviewReport
        {
            GeneratedAtUtc = DateTime.UtcNow,
            DryRun = true
        };

        var reasons = new[]
        {
            "Kanji not found.",
            "Invalid English meanings.",
            "Invalid TranslationJson.",
            "Empty or invalid Vietnamese meanings."
        };

        for (var i = 0; i < reasons.Length; i++)
        {
            report.Items.Add(new KanjiBatchReviewReportItem
            {
                KanjiId = 900001 + i,
                Kanji = i == 0 ? "" : "\u8A66",
                AIQualityStatus = "Skipped",
                IsAIApproved = false,
                ReviewReason = reasons[i],
                SourceHash = string.Empty,
                AuditMatched = false,
                SaverDryRunAccepted = false,
                TransactionCheckPassed = false
            });
        }

        Assert.True(report.DryRun);
        Assert.Equal(4, report.Items.Count);

        Assert.Equal(
            reasons,
            report.Items.Select(x => x.ReviewReason));

        Assert.All(report.Items, item =>
        {
            Assert.Equal("Skipped", item.AIQualityStatus);
            Assert.False(item.IsAIApproved);
            Assert.False(item.AuditMatched);
            Assert.False(item.SaverDryRunAccepted);
            Assert.False(item.TransactionCheckPassed);
            Assert.Equal(string.Empty, item.SourceHash);
        });
    }
}
