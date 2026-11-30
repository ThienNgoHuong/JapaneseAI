using System.Text.RegularExpressions;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace JapaneseAI.Api.Controllers;

[ApiController]
[Route("api/readings")]
public sealed partial class ReadingsController(IReadingService service, IReadingRepository repository,
    IConfiguration configuration, IWebHostEnvironment environment) : ControllerBase
{
    [HttpGet("sources")]
    public async Task<IActionResult> Sources(CancellationToken token) => Ok(await service.SourcesAsync(token));

    [HttpGet]
    public async Task<IActionResult> Search([FromQuery] string? source, [FromQuery] string? q, [FromQuery] string? length,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken token = default)
    {
        try { return Ok(await service.SearchAsync(source, q, length, page, pageSize, token)); }
        catch (ArgumentException e) { return BadRequest(new { message = e.Message }); }
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id, CancellationToken token)
    {
        if (id <= 0) return BadRequest();
        var result = await service.GetAsync(id, token);
        return result is null ? NotFound() : Ok(result);
    }

    [GeneratedRegex(@"^(aozora|digital-agency|wikipedia)/[a-f0-9]{64}/(original\.(jpg|png|webp)|thumb\.webp)$")]
    private static partial Regex StoragePattern();

    [HttpGet("media/{id:int}/{variant}")]
    [ResponseCache(Duration = 86400)]
    public async Task<IActionResult> Media(int id, string variant, CancellationToken token)
    {
        if (variant is not ("original" or "thumbnail")) return NotFound();
        var media = await repository.MediaAsync(id, token);
        if (media is null) return NotFound();
        var key = variant == "thumbnail" ? media.ThumbnailKey : media.StorageKey;
        if (!StoragePattern().IsMatch(key)) return NotFound();
        var repoRoot = Directory.Exists(Path.Combine(environment.ContentRootPath, "JapaneseAI.DAL"))
            ? environment.ContentRootPath : Path.GetFullPath(Path.Combine(environment.ContentRootPath, ".."));
        var root = configuration["Reading:MediaRoot"] ?? Path.Combine(repoRoot, "data", "reading-media");
        var path = Path.Combine(Path.GetFullPath(root), key.Replace('/', Path.DirectorySeparatorChar));
        if (!System.IO.File.Exists(path)) return NotFound();
        var contentType = variant == "thumbnail" ? "image/webp" : media.ContentType;
        if (contentType is not ("image/jpeg" or "image/png" or "image/webp")) return NotFound();
        Response.Headers.XContentTypeOptions = "nosniff";
        return PhysicalFile(path, contentType, enableRangeProcessing: true);
    }
}
