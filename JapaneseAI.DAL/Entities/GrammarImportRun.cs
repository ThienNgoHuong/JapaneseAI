namespace JapaneseAI.DAL.Entities;
public class GrammarImportRun
{
    public long Id
    {
        get; set;
    }
    public string SourceName { get; set; } = "Hanabira";
    public string SourceRevision { get; set; } = string.Empty;
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt
    {
        get; set;
    }
    public string Status { get; set; } = "Running";
    public int InsertedPoints
    {
        get; set;
    }
    public int SkippedPoints
    {
        get; set;
    }
    public int ExampleCount
    {
        get; set;
    }
    public string ManifestJson { get; set; } = string.Empty;
}
