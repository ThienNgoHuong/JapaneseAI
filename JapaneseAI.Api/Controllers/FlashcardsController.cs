using JapaneseAI.BLL.Interfaces;
using JapaneseAI.BLL.DTOs.Flashcards;
using System.Security.Claims;
using JapaneseAI.BLL.Services;
using Microsoft.AspNetCore.Mvc;

namespace JapaneseAI.Api.Controllers;
[ApiController]
[Route("api/flashcards")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class FlashcardsController : ControllerBase
{
    private readonly IFlashcardService _service;
    public FlashcardsController(IFlashcardService service)
    {
        _service = service;
    }

    private async Task<IActionResult> Run(Func<Guid, Task<object?>> action)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var owner) || owner == Guid.Empty)
            return Unauthorized();
        try
        {
            var result = await action(owner);
            return result is null ? NoContent() : Ok(result);
        }
        catch (ArgumentException e)
        {
            return BadRequest(new
            {
                message = e.Message
            });
        }
        catch (FlashcardMissingException)
        {
            return NotFound(new
            {
                message = "Không tìm thấy bộ thẻ hoặc thẻ này."
            });
        }
        catch (FlashcardConflictException e)
        {
            return Conflict(new
            {
                message = e.Message
            });
        }
    }

    [HttpGet("decks")]
    public Task<IActionResult> Decks(CancellationToken token) => Run(async owner => await _service.ListAsync(owner, token));
    [HttpPost("decks")]
    public Task<IActionResult> AddDeck(FlashcardDeckInput input, CancellationToken token) => Run(async owner => await _service.SaveDeckAsync(owner, null, input, token));
    [HttpPut("decks/{id:guid}")]
    public Task<IActionResult> EditDeck(Guid id, FlashcardDeckInput input, CancellationToken token) => Run(async owner => await _service.SaveDeckAsync(owner, id, input, token));
    [HttpDelete("decks/{id:guid}")]
    public Task<IActionResult> DeleteDeck(Guid id, Guid version, CancellationToken token) => Run(async owner =>
    {
        await _service.DeleteDeckAsync(owner, id, version, token);
        return null;
    });
    [HttpGet("decks/{id:guid}/cards")]
    public Task<IActionResult> Cards(Guid id, string? q = null, int offset = 0, int limit = 40, CancellationToken token = default) => Run(async owner => await _service.PageAsync(owner, id, q, offset, limit, token));
    [HttpPost("cards")]
    public Task<IActionResult> AddCard(FlashcardInput input, CancellationToken token) => Run(async owner => await _service.SaveCardAsync(owner, null, input, token));
    [HttpPut("cards/{id:guid}")]
    public Task<IActionResult> EditCard(Guid id, FlashcardInput input, CancellationToken token) => Run(async owner => await _service.SaveCardAsync(owner, id, input, token));
    [HttpDelete("cards/{id:guid}")]
    public Task<IActionResult> DeleteCard(Guid id, Guid version, CancellationToken token) => Run(async owner =>
    {
        await _service.DeleteCardAsync(owner, id, version, token);
        return null;
    });
}
