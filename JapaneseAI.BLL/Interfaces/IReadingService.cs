using JapaneseAI.BLL.DTOs.Reading;

namespace JapaneseAI.BLL.Interfaces;
public interface IReadingService
{
    Task<List<ReadingSourceDto>> SourcesAsync(CancellationToken token);
    Task<ReadingPageDto> SearchAsync(
        string? source,
        string? query,
        string? length,
        int page,
        int pageSize,
        CancellationToken token);
    Task<JapaneseAI.BLL.DTOs.MediaFileDto?> MediaAsync(int id, string variant, CancellationToken token);
    Task<ReadingDetailDto?> GetAsync(int id, CancellationToken token);
}
