using JapaneseAI.BLL.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace JapaneseAI.Api.Controllers;

[ApiController]
[Route("api/grammars")]
public sealed class GrammarController(IGrammarService service) : ControllerBase
{
    [HttpGet("levels")]
    public async Task<IActionResult> Levels(CancellationToken token) => Ok(await service.LevelsAsync(token));

    [HttpGet]
    public async Task<IActionResult> Search([FromQuery] int? level = 5, [FromQuery] string? q = null,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken token = default)
    {
        try { return Ok(await service.SearchAsync(level, q, page, pageSize, token)); }
        catch (ArgumentException exception) { return BadRequest(new { message = exception.Message }); }
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Detail(int id, CancellationToken token)
    {
        if (id <= 0) return BadRequest(new { message = "Invalid grammar ID." });
        var result = await service.GetAsync(id, token);
        return result is null ? NotFound(new { message = "Grammar point not found." }) : Ok(result);
    }
}
