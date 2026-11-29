using JapaneseAI.BLL.DTOs.Grammar;

namespace JapaneseAI.BLL.Interfaces;

public interface IGrammarService
{
    Task<List<GrammarLevelResponse>> LevelsAsync(CancellationToken token = default);
    Task<GrammarPageResponse> SearchAsync(int? level, string? query, int page, int pageSize, CancellationToken token = default);
    Task<GrammarDetailResponse?> GetAsync(int id, CancellationToken token = default);
}
