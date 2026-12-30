using System.Security.Claims;
using JapaneseAI.BLL.DTOs.Dokkai;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.BLL.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JapaneseAI.Api.Controllers;
[ApiController, Authorize, Route("api/jlpt-readings"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DokkaiController : ControllerBase
{
    private readonly IDokkaiService _service;
    private readonly IConfiguration _configuration;
    public DokkaiController(IDokkaiService service, IConfiguration configuration)
    {
        _service = service;
        _configuration = configuration;
    }

    private Guid Owner => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private bool Admin => User.IsInRole("Admin");

    private async Task<IActionResult> Run<T>(Func<Task<T>> action)
    {
        try
        {
            return Ok(await action());
        }
        catch (LearningMissingException)
        {
            return NotFound();
        }
        catch (LearningConflictException e)
        {
            return Conflict(new
            {
                message = e.Message
            });
        }
        catch (ArgumentException e)
        {
            return BadRequest(new
            {
                message = e.Message
            });
        }
    }

    [HttpPost("jobs/{id:guid}/retry")]
    public Task<IActionResult> Retry(Guid id, CancellationToken ct) => Run(() => _service.Retry(Owner, false, id, ct));
    [Authorize(Roles = "Admin"), HttpPost("admin/jobs/{id:guid}/retry")]
    public Task<IActionResult> RetryAdmin(Guid id, CancellationToken ct) => Run(() => _service.Retry(Owner, true, id, ct));
    [Authorize(Roles = "Admin"), HttpGet("admin/articles/{id:guid}")]
    public Task<IActionResult> Inspect(Guid id, CancellationToken ct) => Run(() => _service.Inspect(id, ct));
    [Authorize(Roles = "Admin"), HttpPut("admin/articles/{id:guid}")]
    public Task<IActionResult> Edit(Guid id, DokkaiContent input, CancellationToken ct) => Run(() => _service.Edit(Owner, id, input, ct));
    [HttpGet("quota")]
    public Task<IActionResult> Quota(CancellationToken ct) => Run(() => _service.Quota(Owner, Admin, ct));
    [HttpPost("jobs")]
    public Task<IActionResult> Generate(GenerateDokkai input, CancellationToken ct) => Run(() => _service.Generate(Owner, Admin, input, ct));
    [HttpGet("jobs")]
    public Task<IActionResult> Jobs(CancellationToken ct) => Run(() => _service.Jobs(Owner, ct));
    [HttpPost("jobs/{id:guid}/cancel")]
    public Task<IActionResult> Cancel(Guid id, CancellationToken ct) => Run(() => _service.Cancel(Owner, false, id, ct));
    [HttpGet]
    public Task<IActionResult> Library(CancellationToken ct) => Run(() => _service.Library(Owner, ct));
    [HttpPost("start")]
    public Task<IActionResult> Start(
        [FromQuery] Guid? article,
        [FromQuery] int? level,
        [FromQuery] string? kind,
        [FromQuery] string? topic,
        CancellationToken ct) => Run(() => _service.Start(Owner, article, level, kind, topic, ct));
    [HttpGet("attempts")]
    public Task<IActionResult> History(CancellationToken ct) => Run(() => _service.History(Owner, ct));
    [HttpGet("attempts/{id:guid}")]
    public Task<IActionResult> Get(Guid id, CancellationToken ct) => Run(() => _service.Get(Owner, id, ct));
    [HttpPost("attempts/{id:guid}/answers")]
    public Task<IActionResult> Answer(Guid id, DokkaiAnswerInput input, CancellationToken ct) => Run(() => _service.Answer(Owner, id, input, ct));
    [HttpPost("{id:guid}/reports")]
    public Task<IActionResult> Report(Guid id, DokkaiReportInput input, CancellationToken ct) => Run(() => _service.Report(Owner, id, input, ct));
    [Authorize(Roles = "Admin"), HttpGet("admin/models")]
    public IActionResult Models() =>
        Ok(_configuration.GetSection("DokkaiAi:AllowedModels").Get<string[]>() ?? ["gemini-3.5-flash-lite"]);
    [Authorize(Roles = "Admin"), HttpGet("admin/settings")]
    public Task<IActionResult> Settings(CancellationToken ct) => Run(() => _service.Config(ct));
    [Authorize(Roles = "Admin"), HttpPut("admin/settings")]
    public Task<IActionResult> Settings(DokkaiConfig input, CancellationToken ct) => Run(() =>
    {
        var allowed = _configuration.GetSection("DokkaiAi:AllowedModels").Get<string[]>() ?? ["gemini-3.5-flash-lite"];
        if (!allowed.Contains(input.Model))
            throw new ArgumentException("Model is not allowed by server configuration.");
        return _service.Configure(Owner, input, ct);
    });
    [Authorize(Roles = "Admin"), HttpGet("admin/jobs")]
    public Task<IActionResult> AllJobs(CancellationToken ct) => Run(() => _service.Jobs(null, ct));
    [Authorize(Roles = "Admin"), HttpPost("admin/jobs/{id:guid}/cancel")]
    public Task<IActionResult> CancelAdmin(Guid id, CancellationToken ct) => Run(() => _service.Cancel(Owner, true, id, ct));
    [Authorize(Roles = "Admin"), HttpGet("admin/articles")]
    public Task<IActionResult> Articles(CancellationToken ct) => Run(() => _service.Library(null, ct));
    [Authorize(Roles = "Admin"), HttpPut("admin/articles/{id:guid}/hidden")]
    public Task<IActionResult> Hide(Guid id, [FromQuery] bool hidden, CancellationToken ct) => Run(() => _service.Hide(id, hidden, ct));
    [Authorize(Roles = "Admin"), HttpGet("admin/reports")]
    public Task<IActionResult> Reports(CancellationToken ct) => Run(() => _service.Reports(ct));
    [Authorize(Roles = "Admin"), HttpPut("admin/reports/{id:guid}")]
    public Task<IActionResult> Resolve(Guid id, [FromQuery] string status, CancellationToken ct) => Run(() => _service.Resolve(id, status, ct));
    [Authorize(Roles = "Admin"), HttpGet("admin/usage")]
    public Task<IActionResult> Usage(CancellationToken ct) => Run(() => _service.Usage(ct));
}
