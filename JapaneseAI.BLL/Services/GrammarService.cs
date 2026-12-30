using System.Text;
using JapaneseAI.BLL.DTOs.Grammar;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.DAL.Repositories.Interfaces;

namespace JapaneseAI.BLL.Services;
public sealed class GrammarService : IGrammarService
{
    private readonly IGrammarRepository _repository;
    public GrammarService(IGrammarRepository repository)
    {
        _repository = repository;
    }

    public async Task<List<GrammarLevelResponse>> LevelsAsync(CancellationToken token = default)
    {
        var counts = await _repository.LevelsAsync(token);
        return new[]
        {
            5,
            4,
            3,
            2,
            1
        }.Select(level => new GrammarLevelResponse(level, counts.GetValueOrDefault(level))).ToList();
    }

    public async Task<GrammarPageResponse> SearchAsync(int? level, string? query, int page, int pageSize, CancellationToken token = default)
    {
        if (level.HasValue && level.Value is < 1 or > 5 || page is < 1 or > 100000 || pageSize is < 1 or > 50 || query?.Length > 100)
            throw new ArgumentException("Invalid level (1-5), page, pageSize (1-50) or query (max 100 characters).");
        var result = await _repository.SearchAsync(level, (query ?? "").Trim().Normalize(NormalizationForm.FormC), page, pageSize, token);
        return new(result.Items.Select(g => new GrammarSummaryResponse(g.Id, g.Title, g.JlptLevel, g.ShortExplanation, g.Formation, g.Examples.Count)).ToList(), result.Total, page, pageSize, (int)Math.Ceiling(result.Total / (double)pageSize));
    }

    public async Task<GrammarDetailResponse?> GetAsync(int id, CancellationToken token = default)
    {
        if (id <= 0)
            return null;
        var g = await _repository.GetAsync(id, token);
        return g is null ? null : new(g.Id, g.Title, g.JlptLevel, g.ShortExplanation, g.LongExplanation, g.Formation, g.Language, g.Examples.OrderBy(e => e.SortOrder).Select(e => new GrammarExampleResponse(e.Id, e.Japanese, e.Romaji, e.EnglishTranslation)).ToList(), g.SourceName, g.SourceUrl, "CC BY 4.0", "https://creativecommons.org/licenses/by/4.0/");
    }
}
