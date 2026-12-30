namespace JapaneseAI.BLL.DTOs.Scripts;
public sealed record KanaAudioDto(
    int Id,
    string Url,
    double Duration,
    string Author,
    string SourceUrl,
    string License,
    string LicenseUrl);
public sealed record KanaCharacterDto(
    int Id,
    string Symbol,
    string SoundKey,
    string Romaji,
    string Group,
    string Row,
    int RowOrder,
    int Column,
    string Note,
    KanaAudioDto? Audio);
public sealed record KanaPageDto(string Script, List<KanaCharacterDto> Items);
