using Microsoft.AspNetCore.Identity;

namespace JapaneseAI.DAL.Entities;
public sealed class ApplicationUser : IdentityUser<Guid>
{
    public bool IsDisabled
    {
        get; set;
    }
    public string DisplayName { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
