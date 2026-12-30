namespace JapaneseAI.DAL.Entities;
public sealed class ScriptAudio
{
    public int Id
    {
        get; set;
    }
    public string Key { get; set; } = "";
    public string OriginalKey { get; set; } = "";
    public string PlaybackKey { get; set; } = "";
    public string OriginalHash { get; set; } = "";
    public string PlaybackHash { get; set; } = "";
    public long Bytes
    {
        get; set;
    }
    public double Duration
    {
        get; set;
    }
    public string SourceUrl { get; set; } = "";
    public string SourceFile { get; set; } = "";
    public string SourceRevision { get; set; } = "";
    public string Author { get; set; } = "";
    public string License { get; set; } = "";
    public string LicenseUrl { get; set; } = "";
    public string QualityStatus { get; set; } = "PendingHumanReview";
}

public sealed class KanaCharacter
{
    public int Id
    {
        get; set;
    }
    public string Script { get; set; } = "";
    public string Symbol { get; set; } = "";
    public string SoundKey { get; set; } = "";
    public string Romaji { get; set; } = "";
    public string Group { get; set; } = "";
    public string Row { get; set; } = "";
    public int RowOrder
    {
        get; set;
    }
    public int Column
    {
        get; set;
    }
    public int SortOrder
    {
        get; set;
    }
    public string Note { get; set; } = "";
    public int? AudioId
    {
        get; set;
    }
    public ScriptAudio? Audio
    {
        get; set;
    }
}

public sealed class ScriptImportRun
{
    public long Id
    {
        get; set;
    }
    public DateTimeOffset CompletedAt
    {
        get; set;
    }
    public string ManifestHash { get; set; } = "";
    public int AudioCount
    {
        get; set;
    }
    public int CharacterCount
    {
        get; set;
    }
    public int Inserted
    {
        get; set;
    }
    public int Updated
    {
        get; set;
    }
}
