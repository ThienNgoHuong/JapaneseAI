using JapaneseAI.BLL.DTOs.Learning;
using System.Security.Claims;
using JapaneseAI.BLL.Services;
using JapaneseAI.BLL.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace JapaneseAI.Api.Controllers;
[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DashboardController : ControllerBase
{
    private readonly IDashboardService _service;
    public DashboardController(IDashboardService service)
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
        catch (LearningMissingException)
        {
            return NotFound(new
            {
                message = "This item is unavailable."
            });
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

    [HttpGet("api/me/dashboard")]
    public Task<IActionResult> Dashboard(CancellationToken ct) => Run(o => _service.Dashboard(o, ct));
}
