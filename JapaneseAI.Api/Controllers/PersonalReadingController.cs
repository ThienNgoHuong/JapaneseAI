using JapaneseAI.BLL.DTOs.Learning;
using System.Security.Claims;
using JapaneseAI.BLL.Services;
using JapaneseAI.BLL.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace JapaneseAI.Api.Controllers;
[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PersonalReadingController : ControllerBase
{
    private readonly IPersonalReadingService _service;
    public PersonalReadingController(IPersonalReadingService service)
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

    [HttpGet("api/me/readings")]
    public Task<IActionResult> Readings(string? filter = null, CancellationToken ct = default) => Run(o => _service.Readings(o, filter, ct));
    [HttpGet("api/me/readings/{id:int}")]
    public Task<IActionResult> Reading(int id, CancellationToken ct) => Run(o => _service.Reading(o, id, ct));
    [HttpPut("api/me/readings/{id:int}")]
    public Task<IActionResult> Reading(int id, ReadingInput input, CancellationToken ct) => Run(o => _service.SaveReading(o, id, input, ct));
}
