using JapaneseAI.BLL.DTOs.Accounts;

namespace JapaneseAI.BLL.Interfaces;
public interface IAdminUserService
{
    Task<AdminUsersDto> ListAsync(string? query, bool? disabled, int page, int pageSize, CancellationToken ct);
    Task<AdminUserDto> GetAsync(Guid id, CancellationToken ct);
    Task<AdminOverviewDto> OverviewAsync(CancellationToken ct);
    Task<AdminUserDto> RenameAsync(Guid id, AdminNameInput input, CancellationToken ct);
    Task<AdminUserDto> StatusAsync(Guid actor, Guid id, AdminStatusInput input, CancellationToken ct);
    Task<bool> SessionValidAsync(Guid id, string? stamp, CancellationToken ct);
    Task BootstrapAsync(AdminBootstrapInput input, CancellationToken ct);
}
