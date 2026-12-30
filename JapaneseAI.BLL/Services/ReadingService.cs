using System.Text;
using System.Text.Json;
using JapaneseAI.BLL.DTOs.Reading;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.DAL.Repositories.Interfaces;

namespace JapaneseAI.BLL.Services;
public sealed class ReadingService : IReadingService
{
    private readonly IReadingRepository _repository;
    public ReadingService(IReadingRepository repository)
    {
        _repository = repository;
    }

    public async Task<JapaneseAI.BLL.DTOs.MediaFileDto?> MediaAsync(int id, string variant, CancellationToken token)
    {
        if (id <= 0 || variant is not ("original" or "thumbnail"))
            return null;
        var media = await _repository.MediaAsync(id, token);
        if (media is null)
            return null;
        return new(variant == "thumbnail" ? media.ThumbnailKey : media.StorageKey, variant == "thumbnail" ? "image/webp" : media.ContentType);
    }

    public async Task<List<ReadingSourceDto>> SourcesAsync(CancellationToken token) =>
        (await _repository.SourcesAsync(token)).Select(r => new ReadingSourceDto(r.Source.Key, r.Source.Name, r.Count)).ToList();
    public async Task<ReadingPageDto> SearchAsync(
        string? source,
        string? query,
        string? length,
        int page,
        int pageSize,
        CancellationToken token)
    {
        source ??= "";
        length ??= "";
        query = (query ?? "").Trim().Normalize(NormalizationForm.FormC);
        if (source is not ("" or "aozora" or "digital-agency" or "wikipedia") || length is not ("" or "short" or "medium" or "long") || page is < 1 or > 100000 || pageSize is < 1 or > 50 || query.Length > 100)
            throw new ArgumentException("Invalid source, length, query (max 100), page or pageSize (1-50).");
        var result = await _repository.SearchAsync(source, query, length, page, pageSize, token);
        return new(result.Items.Select(a => new ReadingSummaryDto(a.Id, a.Title, a.Author, a.Source.Key, a.Source.Name, a.Topic, a.Summary, a.CharacterCount, a.Media.OrderBy(m => m.Id).Select(m => (int?)m.Id).FirstOrDefault(), a.Media.OrderBy(m => m.Id).Select(m => m.Author).FirstOrDefault() ?? "", a.Media.OrderBy(m => m.Id).Select(m => m.License).FirstOrDefault() ?? "")).ToList(), result.Total, page, pageSize, (int)Math.Ceiling(result.Total / (double)pageSize));
    }

    public async Task<ReadingDetailDto?> GetAsync(int id, CancellationToken token)
    {
        var a = await _repository.GetAsync(id, token);
        return a is null ? null : new(a.Id, a.Title, a.Author, a.Source.Key, a.Source.Name, a.Topic, a.CharacterCount, a.SourceUrl, a.Revision, a.Source.License, a.Source.LicenseUrl, a.Attribution, a.Credits, a.Sections.OrderBy(s => s.SortOrder).Select(s => new ReadingSectionDto(s.Id, s.Heading, JsonSerializer.Deserialize<JsonElement>(s.BlocksJson))).ToList(), a.Media.OrderBy(m => m.Id).Select(m => new ReadingMediaDto(m.Id, m.Key, m.AltText, m.Caption, m.Width, m.Height, m.Author, m.License, m.LicenseUrl, m.DescriptionUrl, m.Status)).ToList());
    }
}
