using JapaneseAI.BLL.DTOs.Accounts;

namespace JapaneseAI.BLL.Interfaces;
public interface IAccountService
{
    Task<AccountDto?> GetAsync(Guid id);
    Task<AuthResult> RegisterAsync(RegisterInput input, CancellationToken token);
    Task<AuthResult> LoginAsync(LoginInput input);
    Task<AuthResult> ExternalLoginAsync(ExternalLoginInput input);
    Task<AuthResult> ConfirmAsync(EmailTokenInput input);
    Task<AuthResult> ResendAsync(EmailInput input, CancellationToken token);
    Task<AuthResult> ForgotAsync(EmailInput input, CancellationToken token);
    Task<AuthResult> ResetAsync(ResetInput input);
}

public interface IAccountEmailSender
{
    Task SendAsync(
        string email,
        string subject,
        string route,
        string encodedToken,
        CancellationToken token,
        string language = "vi");
}
