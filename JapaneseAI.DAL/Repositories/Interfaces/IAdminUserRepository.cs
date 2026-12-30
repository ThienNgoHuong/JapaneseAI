using JapaneseAI.DAL.Entities;

namespace JapaneseAI.DAL.Repositories.Interfaces;
public sealed record AdminUserPage(List<ApplicationUser> Items, int Total);
public sealed record AdminTotals(int Total, int Disabled, int Confirmed, int Admins);
public interface IAdminUserRepository
{
    Task<AdminUserPage> ListAsync(string query, bool? disabled, int page, int pageSize, CancellationToken ct);
    Task<AdminTotals> TotalsAsync(CancellationToken ct);
    Task<ApplicationUser?> FindAsync(Guid id, CancellationToken ct);
    Task<IList<string>> RolesAsync(ApplicationUser user);
    Task<Dictionary<Guid, IList<string>>> RolesByUsersAsync(IEnumerable<Guid> userIds, CancellationToken ct);
    Task<bool> SaveAsync(ApplicationUser user);
    Task<string> BootstrapAsync(string email, string name, string password, CancellationToken ct);
}
