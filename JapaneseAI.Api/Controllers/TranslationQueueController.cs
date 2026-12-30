using JapaneseAI.BLL.Interfaces;
using JapaneseAI.BLL.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JapaneseAI.Api.Controllers;
[ApiController, Authorize(Roles = "Admin"), Route("api/admin/translation-queue")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class TranslationQueueController : ControllerBase
{
    private readonly ITranslationQueueService _service;
    public TranslationQueueController(ITranslationQueueService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> List(string type = "Kanji", long after = 0, int limit = 25, CancellationToken ct = default)
    {
        try
        {
            return Ok(await _service.ListAsync(type, after, limit, ct));
        }
        catch (ArgumentException e)
        {
            return BadRequest(new
            {
                message = e.Message
            });
        }
    }

    [HttpGet("{id:long}")]
    public async Task<IActionResult> Detail(long id, CancellationToken ct)
    {
        try
        {
            return Ok(await _service.DetailAsync(id, ct));
        }
        catch (LearningMissingException)
        {
            return NotFound();
        }
    }
}
