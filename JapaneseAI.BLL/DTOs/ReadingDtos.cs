using System.Text.Json;

namespace JapaneseAI.BLL.DTOs.Reading;
public sealed record ReadingSourceDto(string Key, string Name, int Count);
public sealed record ReadingSummaryDto(
    int Id,
    string Title,
    string Author,
    string Source,
    string SourceName,
    string Topic,
    string Summary,
    int CharacterCount,
    int? CoverMediaId,
    string CoverAuthor,
    string CoverLicense);
public sealed record ReadingPageDto(List<ReadingSummaryDto> Items, int TotalCount, int Page, int PageSize, int TotalPages);
public sealed record ReadingSectionDto(int Id, string Heading, JsonElement Blocks);
public sealed record ReadingMediaDto(
    int Id,
    string Key,
    string AltText,
    string Caption,
    int Width,
    int Height,
    string Author,
    string License,
    string LicenseUrl,
    string DescriptionUrl,
    string Status);
public sealed record ReadingDetailDto(
    int Id,
    string Title,
    string Author,
    string Source,
    string SourceName,
    string Topic,
    int CharacterCount,
    string SourceUrl,
    string Revision,
    string License,
    string LicenseUrl,
    string Attribution,
    string Credits,
    List<ReadingSectionDto> Sections,
    List<ReadingMediaDto> Media);
