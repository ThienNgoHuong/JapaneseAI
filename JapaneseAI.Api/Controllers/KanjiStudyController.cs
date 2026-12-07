using JapaneseAI.BLL.Interfaces;
using Microsoft.AspNetCore.Mvc;
namespace JapaneseAI.Api.Controllers;

[ApiController]
[Route("api/kanji-study")]
public sealed class KanjiStudyController(IKanjiStudyService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Page(int level = 5, string? q = null, string sort = "common", int offset = 0, int limit = 80, CancellationToken token = default)
    {
        try { return Ok(await service.PageAsync(level, q, sort, offset, limit, token)); }
        catch (ArgumentException error) { return BadRequest(new { message = error.Message }); }
    }
    [HttpGet("{literal}/vocabulary")]
    public async Task<IActionResult> Vocabulary(string literal, int offset = 0, int limit = 10, CancellationToken token = default)
    {
        try { return Ok(await service.VocabularyAsync(literal, offset, limit, token)); }
        catch (ArgumentException error) { return BadRequest(new { message = error.Message }); }
    }
}
