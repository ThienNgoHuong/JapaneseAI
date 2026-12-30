namespace JapaneseAI.BLL.DTOs.Accounts;
public sealed record AdminUserDto(
    Guid Id,
    string Email,
    string DisplayName,
    bool EmailConfirmed,
    bool IsDisabled,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LockoutEnd,
    string Version,
    IList<string> Roles);
public sealed record AdminUsersDto(IReadOnlyList<AdminUserDto> Items, int Total, int Page, int PageSize);
public sealed record AdminOverviewDto(int TotalUsers, int DisabledUsers, int ConfirmedUsers, int Admins);
public sealed record AdminNameInput(string DisplayName, string Version);
public sealed record AdminStatusInput(bool IsDisabled, string Version);
public sealed class AdminBootstrapInput
{
    public bool Enabled
    {
        get; set;
    }
    public string Email { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Password { get; set; } = "";
}
