using JapaneseAI.BLL.DTOs.Learning;

namespace JapaneseAI.BLL.Interfaces;
public interface IDashboardService
{
    Task<DashboardDto> Dashboard(Guid owner, CancellationToken ct);
}
