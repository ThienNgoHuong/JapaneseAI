using JapaneseAI.DAL.Entities;

namespace JapaneseAI.DAL.Repositories.Interfaces;

public interface IGrammarRepository
{
    Task<Dictionary<int, int>> LevelsAsync(CancellationToken token = default);
    Task<(List<GrammarPoint> Items, int Total)> SearchAsync(int? level, string query, int page, int pageSize, CancellationToken token = default);
    Task<GrammarPoint?> GetAsync(int id, CancellationToken token = default);
}
