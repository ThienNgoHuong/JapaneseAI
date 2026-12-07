using System.Security.Claims;
using JapaneseAI.Api.Auth;
using JapaneseAI.BLL.DTOs.Accounts;
using JapaneseAI.BLL.Interfaces;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
namespace JapaneseAI.Api.Controllers;

[ApiController,Route("api/auth"),EnableRateLimiting("auth"),RequestSizeLimit(16*1024)]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class AuthController(IAccountService accounts,CookieAccountSession session):ControllerBase
{
    [HttpGet("csrf"),AllowAnonymous,DisableRateLimiting]public IActionResult Csrf([FromServices]IAntiforgery antiforgery)=>Ok(new{token=antiforgery.GetAndStoreTokens(HttpContext).RequestToken});
    [HttpPost("register"),AllowAnonymous,EnableRateLimiting("auth-mail")]public async Task<IActionResult> Register(RegisterInput input,CancellationToken token)=>Map(await accounts.RegisterAsync(input,token));
    [HttpPost("login"),AllowAnonymous]public async Task<IActionResult> Login(LoginInput input){var result=await accounts.LoginAsync(input);if(result.Account is not null&&result.Outcome==AuthOutcome.Ok)await session.SignInAsync(result.Account.Id,input.RememberMe);return Map(result);}
    [HttpGet("me"),Authorize,DisableRateLimiting]public async Task<IActionResult> Me(){if(!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier),out var id))return Unauthorized();var result=await accounts.GetAsync(id);return result is null?Unauthorized():Ok(result);}
    [HttpPost("logout"),Authorize,DisableRateLimiting]public async Task<IActionResult> Logout(){await session.SignOutAsync();return NoContent();}
    [HttpPost("confirm-email"),AllowAnonymous]public async Task<IActionResult> Confirm(EmailTokenInput input)=>Map(await accounts.ConfirmAsync(input));
    [HttpPost("resend-confirmation"),AllowAnonymous,EnableRateLimiting("auth-mail")]public async Task<IActionResult> Resend(EmailInput input,CancellationToken token)=>Map(await accounts.ResendAsync(input,token));
    [HttpPost("forgot-password"),AllowAnonymous,EnableRateLimiting("auth-mail")]public async Task<IActionResult> Forgot(EmailInput input,CancellationToken token)=>Map(await accounts.ForgotAsync(input,token));
    [HttpPost("reset-password"),AllowAnonymous]public async Task<IActionResult> Reset(ResetInput input)=>Map(await accounts.ResetAsync(input));
    private IActionResult Map(AuthResult result){object body=result.Account is not null?result.Account:new{message=result.Message};return result.Outcome switch{AuthOutcome.Ok=>Ok(body),AuthOutcome.Accepted=>Accepted(body),AuthOutcome.Unauthorized=>Unauthorized(body),AuthOutcome.Unavailable=>StatusCode(503,body),_=>BadRequest(body)};}
}
