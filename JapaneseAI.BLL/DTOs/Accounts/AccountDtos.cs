using System.ComponentModel.DataAnnotations;

namespace JapaneseAI.BLL.DTOs.Accounts;
public sealed record RegisterInput(
    [Required, EmailAddress, MaxLength(254)] string Email,
    [Required, MinLength(8), MaxLength(128)] string Password,
    [Required, MaxLength(80)] string DisplayName,
    [RegularExpression("^(vi|en)$")] string Language = "vi");
public sealed record LoginInput(
    [Required, EmailAddress, MaxLength(254)] string Email,
    [Required, MinLength(8), MaxLength(128)] string Password,
    bool RememberMe = false);
public sealed record EmailInput(
    [Required, EmailAddress, MaxLength(254)] string Email,
    [RegularExpression("^(vi|en)$")] string Language = "vi");
public sealed record EmailTokenInput([Required, EmailAddress, MaxLength(254)] string Email, [Required, MaxLength(4096)] string Token);
public sealed record ResetInput(
    [Required, EmailAddress, MaxLength(254)] string Email,
    [Required, MaxLength(4096)] string Token,
    [Required, MinLength(8), MaxLength(128)] string Password);
public sealed record ExternalLoginInput(
    string Provider,
    string ProviderKey,
    string Email,
    bool EmailVerified,
    string DisplayName);
public sealed record AccountDto(Guid Id, string Email, string DisplayName, IList<string> Roles);
public enum AuthOutcome
{
    Ok,
    Accepted,
    Invalid,
    Unauthorized,
    Unavailable
}

public sealed record AuthResult(AuthOutcome Outcome, string Message, AccountDto? Account = null);
