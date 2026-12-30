using System.Net.Mail;
using JapaneseAI.BLL.DTOs.Accounts;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;

namespace JapaneseAI.BLL.Services;
public sealed class AdminUserService : IAdminUserService
{
    private readonly IAdminUserRepository _repository;
    public AdminUserService(IAdminUserRepository repository)
    {
        _repository = repository;
    }

    private static AdminUserDto View(ApplicationUser user, IList<string> roles) =>
        new(user.Id, user.Email ?? "", user.DisplayName, user.EmailConfirmed, user.IsDisabled, user.CreatedAt, user.LockoutEnd, user.ConcurrencyStamp ?? "", roles);
    private async Task<AdminUserDto> View(ApplicationUser user) => View(user, await _repository.RolesAsync(user));
    private async Task<ApplicationUser> Find(Guid id, CancellationToken ct) => await _repository.FindAsync(id, ct) ?? throw new LearningMissingException();
    private static void Version(ApplicationUser user, string version)
    {
        if (string.IsNullOrEmpty(version) || user.ConcurrencyStamp != version)
            throw new LearningConflictException("Account changed. Reload and try again.");
    }

    public async Task<AdminUsersDto> ListAsync(string? query, bool? disabled, int page, int pageSize, CancellationToken ct)
    {
        query = query?.Trim() ?? "";
        if (query.Length > 100 || page < 1 || page > 100000 || pageSize < 1 || pageSize > 50)
            throw new ArgumentException("Invalid user filters.");
        var data = await _repository.ListAsync(query, disabled, page, pageSize, ct);
        var rolesMap = await _repository.RolesByUsersAsync(data.Items.Select(x => x.Id), ct);
        var items = data.Items.Select(user => View(user, rolesMap.GetValueOrDefault(user.Id) ?? Array.Empty<string>())).ToList();
        return new(items, data.Total, page, pageSize);
    }

    public async Task<AdminUserDto> GetAsync(Guid id, CancellationToken ct) => await View(await Find(id, ct));
    public async Task<AdminOverviewDto> OverviewAsync(CancellationToken ct)
    {
        var data = await _repository.TotalsAsync(ct);
        return new(data.Total, data.Disabled, data.Confirmed, data.Admins);
    }

    public async Task<AdminUserDto> RenameAsync(Guid id, AdminNameInput input, CancellationToken ct)
    {
        var name = input.DisplayName?.Trim() ?? "";
        if (name.Length < 1 || name.Length > 80)
            throw new ArgumentException("Display name must contain 1–80 characters.");
        var user = await Find(id, ct);
        Version(user, input.Version);
        user.DisplayName = name;
        if (!await _repository.SaveAsync(user))
            throw new LearningConflictException("Account changed. Reload and try again.");
        return await View(user);
    }

    public async Task<AdminUserDto> StatusAsync(Guid actor, Guid id, AdminStatusInput input, CancellationToken ct)
    {
        var user = await Find(id, ct);
        if (actor == id || (await _repository.RolesAsync(user)).Contains("Admin"))
            throw new ArgumentException("Admin accounts cannot be disabled here.");
        Version(user, input.Version);
        user.IsDisabled = input.IsDisabled;
        user.SecurityStamp = Guid.NewGuid().ToString();
        if (!await _repository.SaveAsync(user))
            throw new LearningConflictException("Account changed. Reload and try again.");
        return await View(user);
    }

    public async Task<bool> SessionValidAsync(Guid id, string? stamp, CancellationToken ct)
    {
        var user = await _repository.FindAsync(id, ct);
        return user is not null && !user.IsDisabled && !string.IsNullOrEmpty(stamp) && user.SecurityStamp == stamp;
    }

    public async Task BootstrapAsync(AdminBootstrapInput input, CancellationToken ct)
    {
        if (!input.Enabled)
            return;
        var email = input.Email?.Trim() ?? "";
        var name = input.DisplayName?.Trim() ?? "";
        if (email.Length > 254 || input.Password.Length > 128 || !MailAddress.TryCreate(email, out var address) || address.Address != email || name.Length < 1 || name.Length > 80 || string.IsNullOrWhiteSpace(input.Password))
            throw new InvalidOperationException("AdminBootstrap configuration is incomplete or invalid.");
        var result = await _repository.BootstrapAsync(email, name, input.Password, ct);
        if (result == "collision")
            throw new InvalidOperationException("AdminBootstrap email belongs to a non-admin account. Choose another email.");
        if (result == "invalid")
            throw new InvalidOperationException("AdminBootstrap failed. Check the password policy and configuration.");
    }
}
