using JapaneseAI.BLL.DTOs.Learning;
using System.Security.Claims;
using JapaneseAI.BLL.Services;
using JapaneseAI.BLL.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace JapaneseAI.Api.Controllers;
[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class QuizController : ControllerBase
{
    private readonly IQuizService _service;
    public QuizController(IQuizService service)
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

    [HttpGet("api/quiz/sessions/active")]
    public Task<IActionResult> Active(CancellationToken ct) => Run(o => _service.ActiveQuiz(o, ct));
    [HttpGet("api/quiz/sessions/{id:guid}")]
    public Task<IActionResult> Quiz(Guid id, CancellationToken ct) => Run(o => _service.GetQuiz(o, id, ct));
    [HttpPost("api/quiz/sessions")]
    public Task<IActionResult> Quiz(QuizInput input, CancellationToken ct) => Run(o => _service.StartQuiz(o, input, ct));
    [HttpPost("api/quiz/sessions/{id:guid}/answers")]
    public Task<IActionResult> Answer(Guid id, QuizAnswer input, CancellationToken ct) => Run(o => _service.AnswerQuiz(o, id, input, ct));
}
