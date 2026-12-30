using JapaneseAI.DAL.Entities;

namespace JapaneseAI.DAL.Repositories.Interfaces;
public interface IAccountRepository
{
    Task<ApplicationUser?> ByEmailAsync(string email);
    Task<ApplicationUser?> ByIdAsync(Guid id);
    Task<bool> CreateAsync(ApplicationUser user, string password);
    Task<bool> CheckPasswordAsync(ApplicationUser user, string password);
    Task<IList<string>> RolesAsync(ApplicationUser user);
    Task<string> ConfirmationTokenAsync(ApplicationUser user);
    Task<bool> ConfirmAsync(ApplicationUser user, string token);
    Task<string> ResetTokenAsync(ApplicationUser user);
    Task<bool> ResetPasswordAsync(ApplicationUser user, string token, string password);
}
