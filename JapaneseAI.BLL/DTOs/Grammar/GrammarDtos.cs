namespace JapaneseAI.BLL.DTOs.Grammar;
public sealed record GrammarLevelResponse(int Level, int Count);
public sealed record GrammarSummaryResponse(int Id, string Title, int JlptLevel, string ShortExplanation, string Formation, int ExampleCount);
public sealed record GrammarPageResponse(List<GrammarSummaryResponse> Items, int TotalCount, int Page, int PageSize, int TotalPages);
public sealed record GrammarExampleResponse(int Id, string Japanese, string Romaji, string EnglishTranslation);
public sealed record GrammarDetailResponse(
    int Id,
    string Title,
    int JlptLevel,
    string ShortExplanation,
    string LongExplanation,
    string Formation,
    string Language,
    List<GrammarExampleResponse> Examples,
    string SourceName,
    string SourceUrl,
    string License,
    string LicenseUrl);
