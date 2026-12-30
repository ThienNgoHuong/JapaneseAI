using JapaneseAI.DAL.Entities;

namespace JapaneseAI.DAL.Repositories.Interfaces;
public interface IAccountRepository
{
    Task<ApplicationUser?> ByEmailAsync(string email);
    Task<ApplicationUser?> ByIdAsync(Guid id);
    Task<ApplicationUser?> ByExternalLoginAsync(string provider, string providerKey);
    Task<bool> CreateAsync(ApplicationUser user, string password);
    Task<bool> CreateExternalAsync(ApplicationUser user, string provider, string providerKey, string providerDisplayName);
    Task<bool> AddExternalLoginAsync(ApplicationUser user, string provider, string providerKey, string providerDisplayName);
    Task<bool> ClaimUnconfirmedForExternalAsync(ApplicationUser user);
    Task<bool> IsLockedOutAsync(ApplicationUser user);
    Task<bool> CheckPasswordAsync(ApplicationUser user, string password);
    Task<IList<string>> RolesAsync(ApplicationUser user);
    Task<string> ConfirmationTokenAsync(ApplicationUser user);
    Task<bool> ConfirmAsync(ApplicationUser user, string token);
    Task<string> ResetTokenAsync(ApplicationUser user);
    Task<bool> ResetPasswordAsync(ApplicationUser user, string token, string password);
}
