using JapaneseAI.DAL.Entities;
using Microsoft.AspNetCore.Identity;

namespace JapaneseAI.Api.Auth;
// Cookie creation is an HTTP concern, separated from account business rules.
public sealed class CookieAccountSession(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn)
{
    public async Task SignInAsync(Guid id, bool remember)
    {
        var user = await users.FindByIdAsync(id.ToString()) ?? throw new InvalidOperationException("Account no longer exists.");
        await signIn.SignInAsync(user, new Microsoft.AspNetCore.Authentication.AuthenticationProperties { IsPersistent = remember, ExpiresUtc = DateTimeOffset.UtcNow.Add(remember ? TimeSpan.FromDays(14) : TimeSpan.FromHours(8)) });
    }

    public Task SignOutAsync() => signIn.SignOutAsync();
}
