using JapaneseAI.BLL.DTOs.Learning;
using System.Security.Claims;
using JapaneseAI.BLL.Services;
using JapaneseAI.BLL.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace JapaneseAI.Api.Controllers;
[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class NotebookController : ControllerBase
{
    private readonly INotebookService _service;
    public NotebookController(INotebookService service)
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

    [HttpGet("api/me/notebook")]
    public Task<IActionResult> Notebook(
        string? q = null,
        string? kind = null,
        string? status = null,
        int offset = 0,
        CancellationToken ct = default) => Run(o => _service.Notebook(o, q, kind, status, offset, ct));
    [HttpPost("api/me/notebook")]
    public Task<IActionResult> Notebook(NotebookInput input, CancellationToken ct) => Run(o => _service.SaveNotebook(o, null, input, ct));
    [HttpPut("api/me/notebook/{id:guid}")]
    public Task<IActionResult> Notebook(Guid id, NotebookInput input, CancellationToken ct) => Run(o => _service.SaveNotebook(o, id, input, ct));
    [HttpDelete("api/me/notebook/{id:guid}")]
    public Task<IActionResult> DeleteNotebook(Guid id, Guid version, CancellationToken ct) => Run(o => _service.DeleteNotebook(o, id, version, ct));
}
