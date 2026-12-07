using JapaneseAI.DAL.Context;
using JapaneseAI.TranslationWorker.Models;
using JapaneseAI.TranslationWorker.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace JapaneseAI.TranslationWorker.Tests;

[CollectionDefinition(
    "AIReviewFailClosedEnvironment",
    DisableParallelization = true)]
[Trait("Category","Unit")]
public sealed class AIReviewFailClosedEnvironmentCollection
{
}

[Collection("AIReviewFailClosedEnvironment")]
[Trait("Category","Unit")]
public sealed class KanjiAIReviewFailClosedTests
{
    private static JapaneseAIDbContext CreateContext()
    {
        // No database provider or connection.
        // An unexpected EF Core database operation must fail.
        var options =
            new DbContextOptionsBuilder<JapaneseAIDbContext>()
                .Options;

        return new JapaneseAIDbContext(options);
    }

    private static KanjiQualityReviewRecord CreateReview() => new()
    {
        KanjiId = 6,
        Kanji = "愛",
        EnglishMeanings = new()
        {
            "love", "affection", "favourite"
        },
        VietnameseMeanings = new()
        {
            "yêu", "tình yêu", "tình cảm", "ưa thích"
        },
        AIQualityStatus = "Approved",
        IsAIApproved = true,
        ReviewReason = "Synthetic fail-closed test."
    };

    private static async Task VerifyBlockedAsync(
        string? environmentValue)
    {
        const string variable = "ENABLE_AI_REVIEW_WRITE";

        var previous = Environment.GetEnvironmentVariable(variable);

        try
        {
            Environment.SetEnvironmentVariable(
                variable, environmentValue);

            await using var db = CreateContext();
            var saver = new KanjiQualityReviewSaver(db);

            // If SaveAsync accesses EF Core database services,
            // this provider-less context will throw.
            var result = await saver.SaveAsync(
                CreateReview(),
                dryRun: false);

            Assert.False(result);
        }
        finally
        {
            Environment.SetEnvironmentVariable(
                variable, previous);
        }
    }

    [Fact]
    public async Task WriteDisabledByDefault_IsBlocked()
    {
        await VerifyBlockedAsync(null);
    }

    [Fact]
    public async Task WriteEnabledByEnvironment_IsStillBlocked()
    {
        await VerifyBlockedAsync("YES");
    }

    [Fact]
    public async Task OtherEnvironmentValue_IsBlocked()
    {
        await VerifyBlockedAsync("yes");
    }

    [Fact]
    public async Task DryRun_RequiresNoDatabaseConnection()
    {
        await using var db = CreateContext();
        var saver = new KanjiQualityReviewSaver(db);

        var result = await saver.SaveAsync(
            CreateReview(),
            dryRun: true);

        Assert.True(result);
    }

    [Fact]
    public async Task InvalidReview_CannotBypassWriteGate()
    {
        await using var db = CreateContext();
        var saver = new KanjiQualityReviewSaver(db);

        var review = CreateReview();
        review.AIQualityStatus = "Approved";
        review.IsAIApproved = false;

        await Assert.ThrowsAsync<ArgumentException>(
            () => saver.SaveAsync(
                review,
                dryRun: false));
    }
}
