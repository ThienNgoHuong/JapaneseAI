using System.Security.Claims;
using JapaneseAI.BLL.DTOs.Accounts;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.BLL.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JapaneseAI.Api.Controllers;
[ApiController, Authorize(Roles = "Admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminUsersController : ControllerBase
{
    private readonly IAdminUserService _service;
    public AdminUsersController(IAdminUserService service)
    {
        _service = service;
    }

    private async Task<IActionResult> Run<T>(Func<Task<T>> action)
    {
        try
        {
            return Ok(await action());
        }
        catch (LearningMissingException)
        {
            return NotFound(new
            {
                message = "Account not found."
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

    [HttpGet("api/admin/overview")]
    public Task<IActionResult> Overview(CancellationToken ct) => Run(() => _service.OverviewAsync(ct));
    [HttpGet("api/admin/users")]
    public Task<IActionResult> List(
        string? q = null,
        bool? disabled = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default) => Run(() => _service.ListAsync(q, disabled, page, pageSize, ct));
    [HttpGet("api/admin/users/{id:guid}")]
    public Task<IActionResult> Get(Guid id, CancellationToken ct) => Run(() => _service.GetAsync(id, ct));
    [HttpPatch("api/admin/users/{id:guid}")]
    public Task<IActionResult> Rename(Guid id, AdminNameInput input, CancellationToken ct) => Run(() => _service.RenameAsync(id, input, ct));
    [HttpPut("api/admin/users/{id:guid}/status")]
    public Task<IActionResult> Status(Guid id, AdminStatusInput input, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actor))
            return Task.FromResult<IActionResult>(Unauthorized());
        return Run(() => _service.StatusAsync(actor, id, input, ct));
    }
}
