using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace JapaneseAI.Api.Auth;
public sealed class ResetTokenOptions : DataProtectionTokenProviderOptions
{
    public ResetTokenOptions()
    {
        Name = "PasswordReset";
        TokenLifespan = TimeSpan.FromHours(1);
    }
}

public sealed class ResetTokenProvider(
    IDataProtectionProvider provider,
    IOptions<ResetTokenOptions> options,
    ILogger<DataProtectorTokenProvider<ApplicationUser>> logger) : DataProtectorTokenProvider<ApplicationUser>(provider, options, logger);
public static class AuthRegistration
{
    public static void AddJapaneseAuth(this WebApplicationBuilder builder)
    {
        var services = builder.Services;
        var configuration = builder.Configuration;
        services.AddIdentity<ApplicationUser, IdentityRole<Guid>>(o =>
        {
            o.User.RequireUniqueEmail = true;
            o.SignIn.RequireConfirmedEmail = true;
            o.Password.RequiredLength = 8;
            o.Password.RequireUppercase = false;
            o.Password.RequireLowercase = false;
            o.Password.RequireDigit = false;
            o.Password.RequireNonAlphanumeric = false;
            o.Lockout.MaxFailedAccessAttempts = 5;
            o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            o.Tokens.PasswordResetTokenProvider = "PasswordReset";
        }).AddEntityFrameworkStores<JapaneseAIDbContext>().AddDefaultTokenProviders().AddTokenProvider<ResetTokenProvider>("PasswordReset");
        services.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = TimeSpan.FromHours(Math.Clamp(configuration.GetValue<double>("Auth:ConfirmationLifetimeHours", 24), 1, 168)));
        services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(5));
        services.ConfigureApplicationCookie(o =>
        {
            o.Cookie.Name = "JapaneseAI.Session";
            o.Cookie.HttpOnly = true;
            o.Cookie.SameSite = SameSiteMode.Lax;
            o.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.None : CookieSecurePolicy.Always;
            o.ExpireTimeSpan = TimeSpan.FromHours(8);
            o.SlidingExpiration = false;
            o.Events.OnValidatePrincipal = async context =>
            {
                await SecurityStampValidator.ValidatePrincipalAsync(context);
                if (context.Principal?.Identity?.IsAuthenticated != true)
                    return;
                var identity = context.HttpContext.RequestServices.GetRequiredService<IOptions<IdentityOptions>>().Value;
                var claim = context.Principal.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                var stamp = context.Principal.FindFirst(identity.ClaimsIdentity.SecurityStampClaimType)?.Value;
                var service = context.HttpContext.RequestServices.GetRequiredService<JapaneseAI.BLL.Interfaces.IAdminUserService>();
                if (!Guid.TryParse(claim, out var id) || !await service.SessionValidAsync(id, stamp, context.HttpContext.RequestAborted))
                {
                    context.RejectPrincipal();
                    await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
                }
            };
            o.Events.OnRedirectToLogin = context =>
            {
                context.Response.StatusCode = 401;
                return Task.CompletedTask;
            };
            o.Events.OnRedirectToAccessDenied = context =>
            {
                context.Response.StatusCode = 403;
                return Task.CompletedTask;
            };
        });
        services.AddAuthorization(o => o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        services.AddAntiforgery(o =>
        {
            o.HeaderName = "X-CSRF-TOKEN";
            o.Cookie.Name = "JapaneseAI.Csrf";
            o.Cookie.HttpOnly = true;
            o.Cookie.SameSite = SameSiteMode.Strict;
            o.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.None : CookieSecurePolicy.Always;
        });
        services.Configure<MvcOptions>(o => o.Filters.Add<AuthCsrfFilter>());
        var keys = Path.GetFullPath(configuration["Auth:DataProtectionRoot"] ?? "../data/auth-keys", builder.Environment.ContentRootPath);
        services.AddDataProtection().SetApplicationName("JapaneseAI").PersistKeysToFileSystem(new DirectoryInfo(keys));
        services.AddScoped<AuthEmailSender>();
        services.AddSingleton<IGoogleOidcKeysProvider, GoogleOidcKeysProvider>();
        services.AddScoped<IGoogleOAuthService, GoogleOAuthService>();
        services.AddHttpClient("GoogleOAuth", client => client.Timeout = TimeSpan.FromSeconds(15));
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = 429;
            o.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions { PermitLimit = 15, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
            o.AddPolicy("auth-mail", context => RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
        });
    }
}
