using System.Security.Claims;
using JapaneseAI.BLL.DTOs.Learning;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.BLL.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JapaneseAI.Api.Controllers;
[ApiController, Authorize]
[Route("api/me/writing-practice")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class WritingPracticeController : ControllerBase
{
    private readonly IWritingPracticeService _service;
    public WritingPracticeController(IWritingPracticeService service)
    {
        _service = service;
    }

    private async Task<IActionResult> Run<T>(Func<Guid, Task<T>> action)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var owner) || owner == Guid.Empty)
            return Unauthorized();
        try
        {
            return Ok(await action(owner));
        }
        catch (ArgumentException e)
        {
            return BadRequest(new
            {
                message = e.Message
            });
        }
        catch (LearningConflictException e)
        {
            return Conflict(new
            {
                message = e.Message
            });
        }
    }

    [HttpPost("attempts")]
    public Task<IActionResult> Save(WritingInput input, CancellationToken ct) => Run(o => _service.SaveAsync(o, input, ct));
    [HttpGet("progress")]
    public Task<IActionResult> Progress([FromQuery] string? script, CancellationToken ct) => Run(o => _service.ProgressAsync(o, script, ct));
}
