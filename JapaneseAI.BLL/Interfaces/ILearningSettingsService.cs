using JapaneseAI.BLL.DTOs.Learning;

namespace JapaneseAI.BLL.Interfaces;
public interface ILearningSettingsService
{
    Task<LearningSettingsDto> Settings(Guid owner, CancellationToken ct);
    Task<LearningSettingsDto> SaveSettings(Guid owner, SettingsInput input, CancellationToken ct);
}
