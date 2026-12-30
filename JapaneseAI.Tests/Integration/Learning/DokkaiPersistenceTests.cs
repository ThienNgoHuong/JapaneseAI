using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using JapaneseAI.BLL.DTOs.Dokkai;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.BLL.Services;
using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace JapaneseAI.Tests.Integration.Learning;
[Trait("Category", "Integration")]
public class DokkaiPersistenceTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Value = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Value;
    }

    private sealed class Fake(bool invalid = false) : IDokkaiLlm
    {
        public Task<LlmDokkaiResult> Generate(string m, LlmDokkaiRequest r, CancellationToken ct) =>
            Task.FromResult(new LlmDokkaiResult(new("Fixture", [new string('a', 80)], invalid ? [] : [new("Q", ["a", "b", "c", "d"], 0, "Because", null, "aaa")]), 10, 20, null));
    }

    private sealed class LateProvider : IDokkaiLlm
    {
        public TaskCompletionSource Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async Task<LlmDokkaiResult> Generate(string model, LlmDokkaiRequest request, CancellationToken ct)
        {
            Started.TrySetResult();
            await Release.Task;
            return await new Fake().Generate(model, request, CancellationToken.None);
        }
    }

    [LearningPersistenceFact]
    public async Task ConcurrentReservationGenerationAnswerPrivacyAndFailureRefund()
    {
        var connection = Environment.GetEnvironmentVariable("JAPANESEAI_TEST_CONNECTION")!;
        Assert.Equal("japanese_ai_test_db", new NpgsqlConnectionStringBuilder(connection).Database);
        var options = new DbContextOptionsBuilder<JapaneseAIDbContext>().UseNpgsql(connection).Options;
        var owner = Guid.NewGuid();
        var other = Guid.NewGuid();
        var clock = new Clock();
        await using var db = new JapaneseAIDbContext(options);
        var recorder = new AiUsageService(new AiUsageRepository(options), clock, NullLogger<AiUsageService>.Instance);
        var service = new DokkaiService(new DokkaiRepository(db), new Fake(), clock, recorder);
        var original = await service.Config(default);
        try
        {
            await service.Configure(owner, original with
            {
                Enabled = true,
                Paused = false,
                RequestsPerMinute = 100,
                Concurrency = 1
            }, default);
            var operation = Guid.NewGuid();
            async Task<DokkaiJobView> Generate()
            {
                await using var local = new JapaneseAIDbContext(options);
                return await new DokkaiService(new DokkaiRepository(local), new Fake(), clock).Generate(owner, false, new(operation, 5, "short", "Daily life"), default);
            }

            var concurrent = await Task.WhenAll(Generate(), Generate());
            Assert.Equal(concurrent[0].Id, concurrent[1].Id);
            await Assert.ThrowsAsync<LearningConflictException>(() => service.Generate(owner, false, new(Guid.NewGuid(), 5, "short", "Travel"), default));
            Assert.Equal(1, (await service.Quota(owner, false, default)).Reserved);
            await service.Process(default);
            var job = (await service.Jobs(owner, default)).Single();
            Assert.Equal("Succeeded", job.Status);
            Assert.NotNull(job.ArticleId);
            Assert.Empty(await service.Library(other, default));
            await Assert.ThrowsAsync<LearningMissingException>(() => service.Start(other, job.ArticleId, null, null, null, default));
            var attempt = await service.Start(owner, job.ArticleId, null, null, null, default);
            Assert.Null(attempt.Questions[0].Correct);
            Assert.Null(attempt.Questions[0].ExplanationVi);
            var card = (await service.Library(owner, default)).Single();
            Assert.Equal("InProgress", card.Status);
            Assert.Equal(attempt.Id, card.ActiveAttemptId);
            await Assert.ThrowsAsync<LearningMissingException>(() => service.Get(other, attempt.Id, default));
            var done = await service.Answer(owner, attempt.Id, new(attempt.Version, [0], true), default);
            Assert.Equal(1, done.Score);
            Assert.Equal(0, done.Questions[0].Correct);
            var finishedCard = (await service.Library(owner, default)).Single();
            Assert.Equal("Completed", finishedCard.Status);
            Assert.Equal(1, finishedCard.CompletedCount);
            Assert.Equal(1, finishedCard.LatestScore);
            Assert.Equal(done.Version, (await service.Answer(owner, attempt.Id, new(attempt.Version, [0], true), default)).Version);
            await service.Report(owner, job.ArticleId!.Value, new(0, "answer", "Fixture report"), default);
            await service.Report(owner, job.ArticleId.Value, new(0, "answer", "Fixture report"), default);
            Assert.Single(await service.Reports(default), x => x.ArticleId == job.ArticleId);
            var next = await service.Start(owner, job.ArticleId, null, null, null, default);
            Assert.NotEqual(attempt.Id, next.Id);
            clock.Value = clock.Value.AddMinutes(1);
            var badJob = await service.Generate(other, false, new(Guid.NewGuid(), 5, "short", "Daily life"), default);
            // Simulate the pre-v2 persisted setting: it must still allow only one retry.
            await db.Set<DokkaiSettings>().ExecuteUpdateAsync(update => update.SetProperty(s => s.Retries, 2));
            var bad = new DokkaiService(new DokkaiRepository(db), new Fake(true), clock, recorder);
            for (var i = 0; i < 3; i++)
            {
                await bad.Process(default);
                clock.Value = clock.Value.AddMinutes(1);
            }

            Assert.Equal("Failed", (await service.Jobs(other, default)).Single().Status);
            Assert.Equal(2, (await service.Jobs(other, default)).Single().Calls);
            var quota = await service.Quota(other, false, default);
            Assert.Equal(0, quota.Used);
            Assert.Equal(0, quota.Reserved);
            Assert.Empty(await service.Library(other, default));
            var failedUsage = await db.Set<AiUsageEntry>().AsNoTracking().Where(x => x.JobId == badJob.Id).ToArrayAsync();
            Assert.Equal(2, failedUsage.Length);
            Assert.All(failedUsage, x =>
            {
                Assert.Equal("Failed", x.Status);
                Assert.Equal(10L, x.InputTokens);
                Assert.Equal(20L, x.OutputTokens);
            });
            Assert.All(await service.Jobs(other, default), j => Assert.Equal("", j.Error));
            Assert.Contains(await service.Jobs(null, default), j => j.Id == badJob.Id && !string.IsNullOrWhiteSpace(j.Error));
            // Admin bypasses both the daily quota and the single-active-job user restriction.
            for (var n = 0; n < 4; n++)
                await service.Generate(other, true, new(Guid.NewGuid(), 5, "short", "Admin fixture"), default);
            Assert.Equal(4, (await service.Jobs(other, default)).Count(x => x.Status == "Queued"));
            Assert.True((await service.Quota(other, true, default)).Exempt);
            // Even a provider that returns AFTER cancellation cannot publish a partial/late article.
            foreach (var queued in (await service.Jobs(other, default)).Where(x => x.Status == "Queued"))
                await service.Cancel(other, false, queued.Id, default);
            clock.Value = clock.Value.AddMinutes(1);
            var cancellationJob = await service.Generate(other, false, new(Guid.NewGuid(), 5, "short", "Cancel fixture"), default);
            var late = new LateProvider();
            var processing = new DokkaiService(new DokkaiRepository(db), late, clock).Process(default);
            await late.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));
            try
            {
                await using var cancellationDb = new JapaneseAIDbContext(options);
                var cancellationService = new DokkaiService(new DokkaiRepository(cancellationDb), new Fake(), clock);
                Assert.True(await cancellationService.Cancel(other, false, cancellationJob.Id, default));
                Assert.True(await cancellationService.Cancel(other, false, cancellationJob.Id, default));
            }
            finally
            {
                late.Release.TrySetResult();
            }

            await processing;
            Assert.Equal("Cancelled", (await service.Jobs(other, default)).Single(x => x.Id == cancellationJob.Id).Status);
            Assert.Empty(await service.Library(other, default));
            Assert.Equal(0, (await service.Quota(other, false, default)).Reserved);
            Assert.Equal(0, (await service.Quota(other, false, default)).Used);
            var legacy = new DokkaiArticle
            {
                OwnerId = other,
                Level = 1,
                Kind = "long",
                Topic = "Legacy",
                Title = "Old",
                ContentJson = JsonSerializer.Serialize(new DokkaiContent("Old", ["old single-block text"], Enumerable.Range(0, 4).Select(n => new DokkaiQuestion("Q", ["A", "B", "C", "D"], 0, "Old", null, "old")).ToArray()), new JsonSerializerOptions(JsonSerializerDefaults.Web)),
                CreatedAt = clock.Value
            };
            db.Add(legacy);
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();
            var before = (await db.Set<DokkaiArticle>().SingleAsync(x => x.Id == legacy.Id)).ContentJson;
            var legacyAttempt = await service.Start(other, legacy.Id, null, null, null, default);
            Assert.Equal("old single-block text", legacyAttempt.Passages.Single());
            db.ChangeTracker.Clear();
            Assert.Equal(before, (await db.Set<DokkaiArticle>().SingleAsync(x => x.Id == legacy.Id)).ContentJson);
            var randomOperation = Guid.NewGuid();
            var randomTopicJob = await service.Generate(other, false, new(randomOperation, 5, "short", ""), default);
            Assert.Contains(randomTopicJob.Topic, DokkaiPolicy.Topics);
            var sameRandomTopic = await service.Generate(other, false, new(randomOperation, 5, "short", ""), default);
            Assert.Equal(randomTopicJob.Id, sameRandomTopic.Id);
            Assert.Equal(randomTopicJob.Topic, sameRandomTopic.Topic);
            await service.Cancel(other, false, randomTopicJob.Id, default);
        }
        finally
        {
            db.ChangeTracker.Clear();
            var ids = await db.Set<DokkaiJob>().Where(x => x.OwnerId == owner || x.OwnerId == other).Select(x => x.Id).ToListAsync();
            await db.Set<AiUsageEntry>().Where(x => x.JobId != null && ids.Contains(x.JobId.Value)).ExecuteDeleteAsync();
            await db.Set<DokkaiUsage>().Where(x => ids.Contains(x.JobId)).ExecuteDeleteAsync();
            await db.Set<DokkaiReport>().Where(x => x.OwnerId == owner || x.OwnerId == other).ExecuteDeleteAsync();
            await db.Set<DokkaiAttempt>().Where(x => x.OwnerId == owner || x.OwnerId == other).ExecuteDeleteAsync();
            await db.Set<DokkaiJob>().Where(x => x.OwnerId == owner || x.OwnerId == other).ExecuteDeleteAsync();
            await db.Set<DokkaiArticle>().Where(x => x.OwnerId == owner || x.OwnerId == other).ExecuteDeleteAsync();
            var current = await service.Config(default);
            await service.Configure(owner, original with
            {
                Version = current.Version
            }, default);
            await db.Set<DokkaiSettingAudit>().Where(x => x.OwnerId == owner).ExecuteDeleteAsync();
        }
    }
}
