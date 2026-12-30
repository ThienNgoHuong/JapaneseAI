using System.Text.RegularExpressions;
using JapaneseAI.BLL.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace JapaneseAI.Api.Controllers;
[ApiController]
[Route("api/scripts")]
public sealed partial class ScriptsController : ControllerBase
{
    private readonly IScriptService _service;
    private readonly IConfiguration _configuration;
    private readonly IWebHostEnvironment _environment;
    public ScriptsController(IScriptService service, IConfiguration configuration, IWebHostEnvironment environment)
    {
        _service = service;
        _configuration = configuration;
        _environment = environment;
    }

    [Microsoft.AspNetCore.Authorization.AllowAnonymous]
    [HttpGet("kana/{script}")]
    public async Task<IActionResult> Kana(string script, CancellationToken token)
    {
        try
        {
            return Ok(await _service.KanaAsync(script, token));
        }
        catch (ArgumentException error)
        {
            return BadRequest(new
            {
                message = error.Message
            });
        }
    }

    [GeneratedRegex(@"^playback/[a-f0-9]{64}\.mp3$")]
    private static partial Regex PlaybackPattern();
    [Microsoft.AspNetCore.Authorization.AllowAnonymous]
    [HttpGet("audio/{id:int}")]
    [ResponseCache(Duration = 86400)]
    public async Task<IActionResult> Audio(int id, CancellationToken token)
    {
        if (id <= 0)
            return NotFound();
        var audio = await _service.AudioAsync(id, token);
        if (audio is null || !PlaybackPattern().IsMatch(audio.StorageKey))
            return NotFound();
        var repoRoot = Directory.Exists(Path.Combine(_environment.ContentRootPath, "JapaneseAI.DAL")) ? _environment.ContentRootPath : Path.GetFullPath(Path.Combine(_environment.ContentRootPath, ".."));
        var root = _configuration["Scripts:AudioRoot"] ?? Path.Combine(repoRoot, "data", "script-audio");
        var path = Path.Combine(Path.GetFullPath(root), audio.StorageKey.Replace('/', Path.DirectorySeparatorChar));
        if (!System.IO.File.Exists(path))
            return NotFound();
        Response.Headers.XContentTypeOptions = "nosniff";
        return PhysicalFile(path, "audio/mpeg", enableRangeProcessing: true);
    }
}
