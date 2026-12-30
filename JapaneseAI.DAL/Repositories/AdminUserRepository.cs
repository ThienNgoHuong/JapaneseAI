using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using JapaneseAI.DAL.Repositories.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.DAL.Repositories;
public sealed class AdminUserRepository : IAdminUserRepository
{
    private readonly JapaneseAIDbContext _context;
    private readonly UserManager<ApplicationUser> _users;
    private readonly RoleManager<IdentityRole<Guid>> _roles;
    public AdminUserRepository(
        JapaneseAIDbContext context,
        UserManager<ApplicationUser> users,
        RoleManager<IdentityRole<Guid>> roles)
    {
        _context = context;
        _users = users;
        _roles = roles;
    }

    public async Task<AdminUserPage> ListAsync(string query, bool? disabled, int page, int pageSize, CancellationToken ct)
    {
        var users = _context.Users.AsNoTracking();
        if (disabled.HasValue)
            users = users.Where(x => x.IsDisabled == disabled.Value);
        if (query.Length > 0)
        {
            var normalized = query.ToUpperInvariant();
            users = users.Where(x => (x.NormalizedEmail != null && x.NormalizedEmail.Contains(normalized)) || x.DisplayName.ToUpper().Contains(normalized));
        }

        return new(await users.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct), await users.CountAsync(ct));
    }

    public async Task<AdminTotals> TotalsAsync(CancellationToken ct) => new(await _context.Users.CountAsync(ct), await _context.Users.CountAsync(x => x.IsDisabled, ct), await _context.Users.CountAsync(x => x.EmailConfirmed, ct), await (
        from ur in _context.UserRoles
        join role in _context.Roles on ur.RoleId equals role.Id
        where role.NormalizedName == "ADMIN"
        select ur.UserId).Distinct().CountAsync(ct));
    public Task<ApplicationUser?> FindAsync(Guid id, CancellationToken ct) => _context.Users.SingleOrDefaultAsync(x => x.Id == id, ct);
    public Task<IList<string>> RolesAsync(ApplicationUser user) => _users.GetRolesAsync(user);
    public async Task<Dictionary<Guid, IList<string>>> RolesByUsersAsync(IEnumerable<Guid> userIds, CancellationToken ct)
    {
        var ids = userIds.Distinct().ToArray();
        if (ids.Length == 0)
            return [];
        var rows = await (
            from ur in _context.UserRoles.AsNoTracking()
            join role in _context.Roles.AsNoTracking() on ur.RoleId equals role.Id
            where ids.Contains(ur.UserId) && role.Name != null
            select new { ur.UserId, Name = role.Name! }).ToListAsync(ct);
        return rows.GroupBy(x => x.UserId).ToDictionary(g => g.Key, g => (IList<string>)g.Select(x => x.Name).ToList());
    }
    public async Task<bool> SaveAsync(ApplicationUser user) => (await _users.UpdateAsync(user)).Succeeded;
    public async Task<string> BootstrapAsync(string email, string name, string password, CancellationToken ct)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(ct);
        if (_context.Database.IsNpgsql())
            await _context.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(563112902)", ct);
        var existing = await _users.FindByEmailAsync(email);
        if (existing is not null)
        {
            var status = await _users.IsInRoleAsync(existing, "Admin") ? "exists" : "collision";
            await transaction.CommitAsync(ct);
            return status;
        }

        foreach (var role in new[]
        {
            "User",
            "Admin"
        }

        )
            if (!await _roles.RoleExistsAsync(role) && !(await _roles.CreateAsync(new IdentityRole<Guid>(role))).Succeeded)
                return "invalid";
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            Email = email,
            UserName = email,
            DisplayName = name,
            EmailConfirmed = true,
            LockoutEnabled = true
        };
        if (!(await _users.CreateAsync(user, password)).Succeeded)
            return "invalid";
        if (!(await _users.AddToRolesAsync(user, new[] { "User", "Admin" })).Succeeded)
            return "invalid";
        await transaction.CommitAsync(ct);
        return "created";
    }
}
