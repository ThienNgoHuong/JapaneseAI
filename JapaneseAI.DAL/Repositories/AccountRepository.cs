using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace JapaneseAI.DAL.Repositories;
public sealed class AccountRepository : IAccountRepository
{
    private readonly UserManager<ApplicationUser> _users;
    public AccountRepository(UserManager<ApplicationUser> users)
    {
        _users = users;
    }

    public Task<ApplicationUser?> ByEmailAsync(string email) => _users.FindByEmailAsync(email);
    public Task<ApplicationUser?> ByIdAsync(Guid id) => _users.FindByIdAsync(id.ToString());
    public Task<ApplicationUser?> ByExternalLoginAsync(string provider, string providerKey) => _users.FindByLoginAsync(provider, providerKey);
    public Task<bool> IsLockedOutAsync(ApplicationUser user) => _users.IsLockedOutAsync(user);

    public async Task<bool> CreateExternalAsync(ApplicationUser user, string provider, string providerKey, string providerDisplayName)
    {
        try
        {
            var created = await _users.CreateAsync(user);
            if (!created.Succeeded)
                return false;
            if (!(await _users.AddToRoleAsync(user, "User")).Succeeded)
            {
                await _users.DeleteAsync(user);
                return false;
            }

            if ((await _users.AddLoginAsync(user, new UserLoginInfo(provider, providerKey, providerDisplayName))).Succeeded)
                return true;
            await _users.DeleteAsync(user);
            return false;
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: "23505" })
        {
            return false;
        }
    }

    public async Task<bool> AddExternalLoginAsync(ApplicationUser user, string provider, string providerKey, string providerDisplayName)
    {
        var result = await _users.AddLoginAsync(user, new UserLoginInfo(provider, providerKey, providerDisplayName));
        return result.Succeeded;
    }

    public async Task<bool> ClaimUnconfirmedForExternalAsync(ApplicationUser user)
    {
        // Pre-hijacking defense: clear any unconfirmed password hash and rotate security stamp
        // before confirming email via a verified external identity provider.
        if (await _users.HasPasswordAsync(user))
        {
            var removed = await _users.RemovePasswordAsync(user);
            if (!removed.Succeeded)
                return false;
        }

        user.EmailConfirmed = true;
        if (!(await _users.UpdateAsync(user)).Succeeded)
            return false;
        return (await _users.UpdateSecurityStampAsync(user)).Succeeded;
    }

    public async Task<bool> CreateAsync(ApplicationUser user, string password)
    {
        try
        {
            var created = await _users.CreateAsync(user, password);
            if (!created.Succeeded)
                return false;
            if ((await _users.AddToRoleAsync(user, "User")).Succeeded)
                return true;
            await _users.DeleteAsync(user);
            return false;
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: "23505" })
        {
            return false;
        }
    }

    public async Task<bool> CheckPasswordAsync(ApplicationUser user, string password)
    {
        if (user.IsDisabled || !user.EmailConfirmed || user.TwoFactorEnabled || await _users.IsLockedOutAsync(user))
            return false;
        if (await _users.CheckPasswordAsync(user, password))
        {
            await _users.ResetAccessFailedCountAsync(user);
            return true;
        }

        if (user.LockoutEnabled)
            await _users.AccessFailedAsync(user);
        return false;
    }

    public Task<IList<string>> RolesAsync(ApplicationUser user) => _users.GetRolesAsync(user);
    public Task<string> ConfirmationTokenAsync(ApplicationUser user) => _users.GenerateEmailConfirmationTokenAsync(user);
    public async Task<bool> ConfirmAsync(ApplicationUser user, string token)
    {
        // Verify even on a replay: knowing an email must never be enough to confirm it.
        if (!await _users.VerifyUserTokenAsync(user, _users.Options.Tokens.EmailConfirmationTokenProvider, UserManager<ApplicationUser>.ConfirmEmailTokenPurpose, token))
            return false;
        if (user.EmailConfirmed)
            return true;
        var result = await _users.ConfirmEmailAsync(user, token);
        if (result.Succeeded)
            return true;
        // Concurrent confirmations may lose the optimistic concurrency update.
        var fresh = await _users.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == user.Id);
        return fresh is { EmailConfirmed: true } && await _users.VerifyUserTokenAsync(fresh, _users.Options.Tokens.EmailConfirmationTokenProvider, UserManager<ApplicationUser>.ConfirmEmailTokenPurpose, token);
    }

    public Task<string> ResetTokenAsync(ApplicationUser user) => _users.GeneratePasswordResetTokenAsync(user);
    public async Task<bool> ResetPasswordAsync(ApplicationUser user, string token, string password)
    {
        if (!(await _users.ResetPasswordAsync(user, token, password)).Succeeded)
            return false;
        await _users.SetLockoutEndDateAsync(user, null);
        await _users.ResetAccessFailedCountAsync(user);
        return true;
    }
}
