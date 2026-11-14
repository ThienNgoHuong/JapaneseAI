using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.TranslationWorker.Models;
using JapaneseAI.TranslationWorker.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Text.Json;

namespace JapaneseAI.Api.Controllers;

[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/admin/kanji-reviews")]
public sealed class KanjiReviewAdminController(JapaneseAIDbContext db, IWebHostEnvironment environment) : ControllerBase
{
    private bool CanUseLocalPreview() =>
        environment.IsDevelopment() &&
        HttpContext.Connection.RemoteIpAddress is { } ip &&
        IPAddress.IsLoopback(ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip);

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] int afterKanjiId = 0,
        [FromQuery] bool needsReviewOnly = false,
        CancellationToken cancellationToken = default)
    {
        if (!CanUseLocalPreview())
            return NotFound();

        const int pageSize = 25;
        var items = await (
            from audit in PendingReviews()
            join kanji in db.Kanjis.AsNoTracking() on audit.EntityId equals kanji.Id
            where kanji.Id > afterKanjiId && (!needsReviewOnly || audit.AIQualityStatus == "NeedsReview")
            orderby kanji.Id
            select new { kanji.Id, kanji.Literal, audit.AIQualityStatus })
            .Take(pageSize + 1).ToListAsync(cancellationToken);
        return Ok(new
        {
            Items = items.Take(pageSize),
            NextAfterKanjiId = items.Count > pageSize ? (int?)items[pageSize - 1].Id : null
        });
    }

    [HttpGet("{kanjiId:int}")]
    public async Task<IActionResult> Detail(int kanjiId, CancellationToken cancellationToken)
    {
        if (!CanUseLocalPreview())
            return NotFound();

        var audit = await PendingReviews().SingleOrDefaultAsync(a => a.EntityId == kanjiId, cancellationToken);
        var literal = await db.Kanjis.AsNoTracking().Where(k => k.Id == kanjiId)
            .Select(k => k.Literal).SingleOrDefaultAsync(cancellationToken);
        if (audit is null || literal is null)
            return NotFound();

        var (english, vietnamese) = await KanjiCurrentMeaningsReader.ReadAsync(db, kanjiId, cancellationToken);
        JsonElement evidence;
        try
        {
            evidence = JsonSerializer.Deserialize<JsonElement>(audit.AIReviewJson!);
            if (evidence.ValueKind != JsonValueKind.Object)
                return Conflict(new { Errors = new[] { "Persisted AI review evidence is invalid." } });
        }
        catch (JsonException)
        {
            return Conflict(new { Errors = new[] { "Persisted AI review evidence is invalid." } });
        }

        return Ok(new
        {
            KanjiId = kanjiId, Literal = literal, EnglishMeanings = english, VietnameseMeanings = vietnamese,
            audit.AIQualityStatus, audit.AIReviewedAt, SourceHash = audit.AIReviewSourceHash, Evidence = evidence,
            CanSave = KanjiHumanReviewSaver.CanSaveToConfiguredDatabase(db)
        });
    }

    [HttpPost("{kanjiId:int}/preview")]
    [Consumes("application/json")]
    [RequestSizeLimit(64 * 1024)]
    public async Task<IActionResult> Preview(
        int kanjiId, PreviewRequest request, CancellationToken cancellationToken)
    {
        if (!CanUseLocalPreview())
            return NotFound();

        if (request.Decision is null || request.Decision.KanjiId != kanjiId ||
            (request.ReportItem is not null && request.ReportItem.KanjiId != kanjiId))
            return BadRequest();

        await using var snapshot = await db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.RepeatableRead, cancellationToken);
        await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY", cancellationToken);
        if (request.ReportItem is null)
        {
            var persisted = await KanjiHumanReviewDatabaseWorkflow.EvaluatePersistedAsync(
                db, request.Decision, cancellationToken);
            return persisted.IsAccepted ? Ok(persisted) : Conflict(persisted);
        }

        var audit = await PendingReviews().SingleOrDefaultAsync(a => a.EntityId == kanjiId, cancellationToken);
        var errors = KanjiAIReviewEvidenceValidator.Validate(audit, request.ReportItem);
        if (errors.Count > 0)
            return Conflict(new { Errors = errors });

        var result = await KanjiHumanReviewDatabaseWorkflow.EvaluateAsync(
            db, request.Decision, request.ReportItem, cancellationToken);
        return result.IsAccepted ? Ok(result) : Conflict(result);
    }

    [HttpGet("sample")]
    public IActionResult Sample()
    {
        if (!CanUseLocalPreview())
            return NotFound();

        var (report, audit) = CreateSample();
        return Ok(new
        {
            report.KanjiId, Literal = report.Kanji, report.EnglishMeanings, report.VietnameseMeanings,
            report.SourceHash, Evidence = JsonSerializer.Deserialize<JsonElement>(audit.AIReviewJson!)
        });
    }

    [HttpPost("{kanjiId:int}/decision")]
    [Consumes("application/json")]
    [RequestSizeLimit(64 * 1024)]
    public async Task<IActionResult> SaveDecision(
        int kanjiId, SaveRequest request, CancellationToken cancellationToken)
    {
        if (!CanUseLocalPreview() || !KanjiHumanReviewSaver.CanSaveToConfiguredDatabase(db))
            return NotFound();
        if (request.Decision is null || request.Decision.KanjiId != kanjiId ||
            (request.ReportItem is not null && request.ReportItem.KanjiId != kanjiId))
            return BadRequest();

        var result = await KanjiHumanReviewSaver.SaveTestDecisionAsync(
            db, request.Decision, request.ReportItem, request.ReviewerName, cancellationToken);
        return result.DatabaseWritten ? Ok(result) : Conflict(result);
    }

    [HttpPost("sample/preview")]
    [Consumes("application/json")]
    [RequestSizeLimit(64 * 1024)]
    public IActionResult PreviewSample(KanjiHumanReviewDecision decision)
    {
        if (!CanUseLocalPreview())
            return NotFound();

        var (report, audit) = CreateSample();
        var result = KanjiHumanReviewWorkflow.Evaluate(
            decision, report, audit, report.EnglishMeanings, report.VietnameseMeanings);
        return result.IsAccepted ? Ok(result) : Conflict(result);
    }

    private static (KanjiBatchReviewReportItem Report, AITranslationRecord Audit) CreateSample()
    {
        var review = new KanjiQualityReviewRecord
        {
            KanjiId = 1, Kanji = "亜", EnglishMeanings = ["Asia"], VietnameseMeanings = ["châu Á"],
            AIQualityStatus = "Approved", IsAIApproved = true,
            ReviewReason = "Nhận xét mẫu để thử quy trình duyệt."
        };
        var payload = KanjiQualityReviewPayloadBuilder.Build(review);
        var report = new KanjiBatchReviewReportItem
        {
            KanjiId = review.KanjiId, Kanji = review.Kanji, EnglishMeanings = review.EnglishMeanings,
            VietnameseMeanings = review.VietnameseMeanings, IsAIApproved = review.IsAIApproved,
            AIQualityStatus = payload.Status, ReviewReason = review.ReviewReason, SourceHash = payload.SourceHash,
            AuditMatched = true, SaverDryRunAccepted = true, TransactionCheckPassed = true
        };
        var audit = new AITranslationRecord
        {
            EntityType = "Kanji", EntityId = review.KanjiId, TargetLanguage = "vie", Status = "Completed",
            AIQualityStatus = payload.Status, AIReviewJson = payload.ReviewJson, AIReviewedAt = payload.ReviewedAt,
            AIReviewSourceHash = payload.SourceHash, TranslationJson = JsonSerializer.Serialize(review.VietnameseMeanings)
        };
        return (report, audit);
    }

    private IQueryable<AITranslationRecord> PendingReviews() =>
        db.AITranslationRecords.AsNoTracking().Where(a =>
            a.EntityType == "Kanji" && a.TargetLanguage == "vie" &&
            a.Status == "Completed" && a.ReviewStatus == "PendingReview" &&
            (a.AIQualityStatus == "Approved" || a.AIQualityStatus == "NeedsReview") &&
            a.AIReviewJson != null && a.AIReviewedAt != null && a.AIReviewSourceHash != null);

    public sealed record PreviewRequest(KanjiHumanReviewDecision Decision, KanjiBatchReviewReportItem? ReportItem);
    public sealed record SaveRequest(
        KanjiHumanReviewDecision Decision, KanjiBatchReviewReportItem? ReportItem, string ReviewerName);
}
