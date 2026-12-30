using System.Security.Claims;
using JapaneseAI.BLL.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JapaneseAI.Api.Controllers;
[ApiController, Authorize, Route("api/me/practice-history"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PracticeHistoryController : ControllerBase
{
    private readonly IPracticeHistoryService _service;
    public PracticeHistoryController(IPracticeHistoryService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> Get(
        string kind = "all",
        string status = "all",
        int page = 1,
        int pageSize = 10,
        CancellationToken ct = default)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var owner))
            return Unauthorized();
        try
        {
            return Ok(await _service.Get(owner, kind, status, page, pageSize, ct));
        }
        catch (ArgumentException e)
        {
            return BadRequest(new
            {
                message = e.Message
            });
        }
    }
}
