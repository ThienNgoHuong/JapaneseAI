using System.Security.Claims;
using JapaneseAI.Api.Auth;
using JapaneseAI.BLL.DTOs.Accounts;
using JapaneseAI.BLL.Interfaces;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.WebUtilities;

namespace JapaneseAI.Api.Controllers;
[ApiController, Route("api/auth"), EnableRateLimiting("auth"), RequestSizeLimit(16 * 1024)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AuthController : ControllerBase
{
    private readonly IAccountService _accounts;
    private readonly CookieAccountSession _session;
    private readonly IGoogleOAuthService _google;
    private readonly IHostEnvironment _environment;

    public AuthController(
        IAccountService accounts,
        CookieAccountSession session,
        IGoogleOAuthService google,
        IHostEnvironment environment)
    {
        _accounts = accounts;
        _session = session;
        _google = google;
        _environment = environment;
    }

    [HttpGet("csrf"), AllowAnonymous, DisableRateLimiting]
    public IActionResult Csrf([FromServices] IAntiforgery antiforgery) => Ok(new { token = antiforgery.GetAndStoreTokens(HttpContext).RequestToken });

    [HttpGet("providers"), AllowAnonymous, DisableRateLimiting]
    public IActionResult Providers() => Ok(new { google = _google.IsConfigured });

    [HttpGet("google/start"), AllowAnonymous]
    public IActionResult GoogleStart([FromQuery] string? returnUrl = null, [FromQuery] bool rememberMe = false)
    {
        var safeReturn = _google.SanitizeReturnUrl(returnUrl);
        if (!_google.IsConfigured)
            return Redirect(LoginErrorUrl("google_unavailable", safeReturn));
        var start = _google.Start(safeReturn, rememberMe);
        Response.Cookies.Append(GoogleOAuthService.StateCookieName, start.ProtectedStateCookie, GoogleStateCookieOptions(TimeSpan.FromMinutes(10)));
        return Redirect(start.AuthorizationUrl);
    }

    [HttpGet("google/callback"), AllowAnonymous]
    public async Task<IActionResult> GoogleCallback(
        [FromQuery] string? code = null,
        [FromQuery] string? state = null,
        [FromQuery] string? error = null,
        CancellationToken token = default)
    {
        Request.Cookies.TryGetValue(GoogleOAuthService.StateCookieName, out var protectedCookie);
        Response.Cookies.Delete(GoogleOAuthService.StateCookieName, GoogleStateCookieOptions(null));

        var callback = await _google.CompleteCallbackAsync(code, state, error, protectedCookie, token);
        if (!callback.Success || callback.Identity is null)
            return Redirect(LoginErrorUrl(callback.ErrorCode ?? "google_failed", callback.ReturnUrl));

        var result = await _accounts.ExternalLoginAsync(callback.Identity);
        if (result.Outcome != AuthOutcome.Ok || result.Account is null)
            return Redirect(LoginErrorUrl(result.Outcome == AuthOutcome.Unauthorized ? "google_disabled" : "google_failed", callback.ReturnUrl));

        await _session.SignInAsync(result.Account.Id, callback.RememberMe);
        var destination = callback.ReturnUrl ?? (result.Account.Roles.Contains("Admin") ? "/admin" : "/dashboard");
        return Redirect(destination);
    }

    private CookieOptions GoogleStateCookieOptions(TimeSpan? maxAge) => new()
    {
        HttpOnly = true,
        SameSite = SameSiteMode.Lax,
        Secure = !_environment.IsDevelopment(),
        Path = "/api/auth/google",
        MaxAge = maxAge,
        IsEssential = true
    };

    private static string LoginErrorUrl(string code, string? returnUrl)
    {
        var query = new Dictionary<string, string?> { ["authError"] = code };
        if (!string.IsNullOrEmpty(returnUrl))
            query["returnUrl"] = returnUrl;
        return QueryHelpers.AddQueryString("/login", query);
    }
    [HttpPost("register"), AllowAnonymous, EnableRateLimiting("auth-mail")]
    public async Task<IActionResult> Register(RegisterInput input, CancellationToken token) => Map(await _accounts.RegisterAsync(input, token));
    [HttpPost("login"), AllowAnonymous]
    public async Task<IActionResult> Login(LoginInput input)
    {
        var result = await _accounts.LoginAsync(input);
        if (result.Account is not null && result.Outcome == AuthOutcome.Ok)
            await _session.SignInAsync(result.Account.Id, input.RememberMe);
        return Map(result);
    }

    [HttpGet("me"), Authorize, DisableRateLimiting]
    public async Task<IActionResult> Me()
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
            return Unauthorized();
        var result = await _accounts.GetAsync(id);
        return result is null ? Unauthorized() : Ok(result);
    }

    [HttpPost("logout"), Authorize, DisableRateLimiting]
    public async Task<IActionResult> Logout()
    {
        await _session.SignOutAsync();
        return NoContent();
    }

    [HttpPost("confirm-email"), AllowAnonymous]
    public async Task<IActionResult> Confirm(EmailTokenInput input) => Map(await _accounts.ConfirmAsync(input));
    [HttpPost("resend-confirmation"), AllowAnonymous, EnableRateLimiting("auth-mail")]
    public async Task<IActionResult> Resend(EmailInput input, CancellationToken token) => Map(await _accounts.ResendAsync(input, token));
    [HttpPost("forgot-password"), AllowAnonymous, EnableRateLimiting("auth-mail")]
    public async Task<IActionResult> Forgot(EmailInput input, CancellationToken token) => Map(await _accounts.ForgotAsync(input, token));
    [HttpPost("reset-password"), AllowAnonymous]
    public async Task<IActionResult> Reset(ResetInput input) => Map(await _accounts.ResetAsync(input));
    private IActionResult Map(AuthResult result)
    {
        object body = result.Account is not null ? result.Account : new
        {
            message = result.Message
        };
        return result.Outcome switch
        {
            AuthOutcome.Ok => Ok(body),
            AuthOutcome.Accepted => Accepted(body),
            AuthOutcome.Unauthorized => Unauthorized(body),
            AuthOutcome.Unavailable => StatusCode(503, body),
            _ => BadRequest(body)
        };
    }
}
