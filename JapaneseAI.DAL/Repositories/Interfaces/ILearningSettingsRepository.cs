using JapaneseAI.DAL.Entities;

namespace JapaneseAI.DAL.Repositories.Interfaces;
public interface ILearningSettingsRepository
{
    Task<LearningSettings?> GetAsync(Guid owner, CancellationToken ct);
    void Add(LearningSettings settings);
}
