using System.Net;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.BLL.Translation.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace JapaneseAI.Api.Controllers;
[ApiController,Authorize(Roles="Admin"),Route("api/admin/kanji-reviews")]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class KanjiReviewAdminController(IReviewService service,IWebHostEnvironment environment):ControllerBase
{
    private bool Local()=>environment.IsDevelopment()&&HttpContext.Connection.RemoteIpAddress is {} ip&&IPAddress.IsLoopback(ip.IsIPv4MappedToIPv6?ip.MapToIPv4():ip);
    [HttpGet]public async Task<IActionResult> List(int afterKanjiId=0,bool needsReviewOnly=false,CancellationToken cancellationToken=default)=>Local()?Ok(await service.ListAsync(afterKanjiId,needsReviewOnly,cancellationToken)):NotFound();
    [HttpGet("{kanjiId:int}")]public async Task<IActionResult> Detail(int kanjiId,CancellationToken cancellationToken)=>Local()?Map(await service.DetailAsync(kanjiId,cancellationToken)):NotFound();
    [HttpGet("sample")]public IActionResult Sample()=>Local()?Ok(service.Sample()):NotFound();
    [HttpPost("{kanjiId:int}/preview"),Consumes("application/json"),RequestSizeLimit(64*1024)]public async Task<IActionResult> Preview(int kanjiId,ReviewPreviewRequest request,CancellationToken cancellationToken)=>Local()?Map(await service.PreviewAsync(kanjiId,request,cancellationToken)):NotFound();
    [HttpPost("{kanjiId:int}/decision"),Consumes("application/json"),RequestSizeLimit(64*1024)]public async Task<IActionResult> SaveDecision(int kanjiId,ReviewSaveRequest request,CancellationToken cancellationToken)=>Local()?Map(await service.SaveAsync(kanjiId,request,cancellationToken)):NotFound();
    [HttpPost("sample/preview"),Consumes("application/json"),RequestSizeLimit(64*1024)]public IActionResult PreviewSample(KanjiHumanReviewDecision decision)=>Local()?Map(service.PreviewSample(decision)):NotFound();
    private IActionResult Map(ReviewResponse result)=>result.Outcome switch{ReviewOutcome.Ok=>Ok(result.Body),ReviewOutcome.Invalid=>BadRequest(),ReviewOutcome.Missing=>NotFound(),_=>Conflict(result.Body)};
}
