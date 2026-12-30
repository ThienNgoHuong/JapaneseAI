using JapaneseAI.BLL.DTOs.Learning;
using System.Security.Claims;
using JapaneseAI.BLL.Services;
using JapaneseAI.BLL.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace JapaneseAI.Api.Controllers;
[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SrsController : ControllerBase
{
    private readonly ISrsService _service;
    public SrsController(ISrsService service)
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

    [HttpGet("api/flashcards/reviews")]
    public Task<IActionResult> Reviews(Guid? deck = null, CancellationToken ct = default) => Run(o => _service.ReviewQueue(o, deck, ct));
    [HttpPost("api/flashcards/reviews")]
    public Task<IActionResult> Reviews(GradeInput input, CancellationToken ct) => Run(o => _service.Grade(o, input, ct));
    [HttpGet("api/flashcards/review-states")]
    public Task<IActionResult> States(Guid? deck = null, CancellationToken ct = default) => Run(o => _service.ReviewStates(o, deck, ct));
    [HttpPut("api/flashcards/review-states/{id:guid}")]
    public Task<IActionResult> State(Guid id, StateInput input, CancellationToken ct) => Run(o => _service.ChangeState(o, id, input, ct));
}
