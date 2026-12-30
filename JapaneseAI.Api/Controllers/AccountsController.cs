using System.Security.Claims;
using JapaneseAI.BLL.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace JapaneseAI.Api.Controllers;
[ApiController, Route("api/account"), ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AccountsController : ControllerBase
{
    private readonly IAccountService _accounts;
    public AccountsController(IAccountService accounts)
    {
        _accounts = accounts;
    }

    [HttpGet("me")]
    public async Task<IActionResult> Me()
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
            return Unauthorized();
        var account = await _accounts.GetAsync(id);
        return account is null ? Unauthorized() : Ok(account);
    }
}
