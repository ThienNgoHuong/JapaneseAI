using JapaneseAI.BLL.DTOs.AiUsage;
using JapaneseAI.BLL.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JapaneseAI.Api.Controllers;
[ApiController, Route("api/admin/ai-usage"), Authorize(Roles = "Admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminAiUsageController : ControllerBase
{
    private readonly IAiUsageService _service;
    public AdminAiUsageController(IAiUsageService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] AiUsageQuery query, CancellationToken ct)
    {
        try
        {
            return Ok(await _service.Query(query, ct));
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
