using JapaneseAI.BLL.DTOs.AiUsage;

namespace JapaneseAI.BLL.Interfaces;
public interface IAiUsageService
{
    Task Record(AiCallRecord call, CancellationToken ct = default);
    Task<AiUsageDashboard> Query(AiUsageQuery query, CancellationToken ct);
}
