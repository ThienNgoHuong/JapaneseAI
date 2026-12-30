using System.Text;
using JapaneseAI.BLL.DTOs.Accounts;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.Extensions.Logging;

namespace JapaneseAI.BLL.Services;
public sealed class AccountService : IAccountService
{
    private readonly IAccountRepository _repository;
    private readonly IAccountEmailSender _mail;
    private readonly ILogger<AccountService> _logger;
    public AccountService(IAccountRepository repository, IAccountEmailSender mail, ILogger<AccountService> logger)
    {
        _repository = repository;
        _mail = mail;
        _logger = logger;
    }

    private const string GenericEmail = "Nếu địa chỉ email phù hợp, hướng dẫn sẽ được gửi. Hãy kiểm tra hộp thư.";
    public async Task<AccountDto?> GetAsync(Guid id)
    {
        var user = await _repository.ByIdAsync(id);
        return user is null ? null : await Profile(user);
    }

    public async Task<AuthResult> RegisterAsync(RegisterInput input, CancellationToken token)
    {
        var name = input.DisplayName.Trim();
        if (name.Length == 0)
            return new(AuthOutcome.Invalid, "Hãy nhập tên hiển thị.");
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            Email = input.Email.Trim(),
            UserName = input.Email.Trim(),
            DisplayName = name
        };
        if (!await _repository.CreateAsync(user, input.Password))
            return new(AuthOutcome.Invalid, "Không thể tạo tài khoản. Kiểm tra email và mật khẩu (tối thiểu 8 ký tự).");
        return await SendConfirmation(user, token, input.Language) ? new(AuthOutcome.Accepted, "Đã tạo tài khoản. Hãy xác nhận email trước khi đăng nhập.") : new(AuthOutcome.Unavailable, "Tài khoản đã tạo nhưng chưa gửi được email. Hãy dùng Gửi lại email xác nhận.");
    }

    public async Task<AuthResult> LoginAsync(LoginInput input)
    {
        var user = await _repository.ByEmailAsync(input.Email.Trim());
        if (user is null)
        {
            await Task.Delay(150);
            return InvalidLogin();
        }

        return await _repository.CheckPasswordAsync(user, input.Password) ? new(AuthOutcome.Ok, "", await Profile(user)) : InvalidLogin();
    }

    public async Task<AuthResult> ConfirmAsync(EmailTokenInput input)
    {
        var user = await _repository.ByEmailAsync(input.Email.Trim());
        var value = Decode(input.Token);
        if (user is null || value is null)
            return InvalidLink();
        return await _repository.ConfirmAsync(user, value) ? new(AuthOutcome.Ok, "Email đã được xác nhận. Bạn có thể đăng nhập.") : InvalidLink();
    }

    public async Task<AuthResult> ResendAsync(EmailInput input, CancellationToken token)
    {
        var user = await _repository.ByEmailAsync(input.Email.Trim());
        if (user is not null && !user.EmailConfirmed)
            await SendConfirmation(user, token, input.Language);
        return new(AuthOutcome.Accepted, GenericEmail);
    }

    public async Task<AuthResult> ForgotAsync(EmailInput input, CancellationToken token)
    {
        var user = await _repository.ByEmailAsync(input.Email.Trim());
        if (user is not null && user.EmailConfirmed)
            await Send(user.Email!, "Đặt lại mật khẩu OhlaJapa", "reset-password", await _repository.ResetTokenAsync(user), token, input.Language);
        return new(AuthOutcome.Accepted, GenericEmail);
    }

    public async Task<AuthResult> ResetAsync(ResetInput input)
    {
        var user = await _repository.ByEmailAsync(input.Email.Trim());
        var value = Decode(input.Token);
        if (user is null || !user.EmailConfirmed || value is null)
            return InvalidLink();
        return await _repository.ResetPasswordAsync(user, value, input.Password) ? new(AuthOutcome.Ok, "Đã đặt lại mật khẩu. Hãy đăng nhập bằng mật khẩu mới.") : new(AuthOutcome.Invalid, "Link không hợp lệ/đã hết hạn hoặc mật khẩu chưa đạt yêu cầu.");
    }

    private async Task<AccountDto> Profile(ApplicationUser user) => new(user.Id, user.Email!, user.DisplayName, await _repository.RolesAsync(user));
    private async Task<bool> SendConfirmation(ApplicationUser user, CancellationToken token, string language = "vi") =>
        await Send(user.Email!, "Xác nhận email OhlaJapa", "confirm-email", await _repository.ConfirmationTokenAsync(user), token, language);
    private async Task<bool> Send(
        string email,
        string subject,
        string route,
        string rawToken,
        CancellationToken token,
        string language = "vi")
    {
        try
        {
            var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(rawToken)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
            await _mail.SendAsync(email, subject, route, encoded, token, language);
            return true;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            _logger.LogWarning("Auth email delivery failed. Check Mail configuration; no recipient or token logged.");
            return false;
        }
    }

    private static string? Decode(string value)
    {
        try
        {
            value = value.Replace('-', '+').Replace('_', '/');
            return Encoding.UTF8.GetString(Convert.FromBase64String(value.PadRight((value.Length + 3) / 4 * 4, '=')));
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static AuthResult InvalidLink() =>
        new(AuthOutcome.Invalid, "Link không hợp lệ, đã dùng hoặc đã hết hạn. Hãy yêu cầu link mới.");
    private static AuthResult InvalidLogin() =>
        new(AuthOutcome.Unauthorized, "Email hoặc mật khẩu chưa đúng, tài khoản chưa xác nhận email hoặc đang tạm khóa.");
}
