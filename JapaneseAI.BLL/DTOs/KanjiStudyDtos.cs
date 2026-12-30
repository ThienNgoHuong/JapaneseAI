namespace JapaneseAI.BLL.DTOs;
public sealed record KanjiStudyItem(string Literal, int Level, int Order, bool Available, KanjiDto? Kanji);
public sealed record KanjiStudyLevel(int Level, int Count);
public sealed record KanjiStudyPage(
    int Level,
    int Total,
    int Offset,
    bool HasMore,
    List<KanjiStudyLevel> Levels,
    List<KanjiStudyItem> Items,
    string SourceUrl,
    string SourceHash);
public sealed record KanjiStudyWord(
    int Id,
    string Word,
    List<string> KanjiForms,
    List<string> Readings,
    List<string> EnglishMeanings,
    List<string> VietnameseMeanings,
    int? JlptLevel);
public sealed record KanjiStudyWords(List<KanjiStudyWord> Items, int Offset, bool HasMore);
