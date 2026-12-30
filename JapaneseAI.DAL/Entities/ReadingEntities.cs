namespace JapaneseAI.DAL.Entities;
public sealed class ReadingSource
{
    public int Id
    {
        get; set;
    }
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    public string Website { get; set; } = "";
    public string License { get; set; } = "";
    public string LicenseUrl { get; set; } = "";
}

public sealed class ReadingArticle
{
    public int Id
    {
        get; set;
    }
    public int ReadingSourceId
    {
        get; set;
    }
    public ReadingSource Source { get; set; } = null!;
    public string SourceKey { get; set; } = "";
    public string Title { get; set; } = "";
    public string Author { get; set; } = "";
    public string Topic { get; set; } = "";
    public string Summary { get; set; } = "";
    public string SourceUrl { get; set; } = "";
    public string Revision { get; set; } = "";
    public string ContentHash { get; set; } = "";
    public string Attribution { get; set; } = "";
    public string Credits { get; set; } = "";
    public int CharacterCount
    {
        get; set;
    }
    public DateTimeOffset ImportedAt
    {
        get; set;
    }
    public List<ReadingSection> Sections { get; set; } = [];
    public List<ReadingMedia> Media { get; set; } = [];
}

public sealed class ReadingSection
{
    public int Id
    {
        get; set;
    }
    public int ReadingArticleId
    {
        get; set;
    }
    public int SortOrder
    {
        get; set;
    }
    public string Heading { get; set; } = "";
    public string BlocksJson { get; set; } = "[]";
}

public sealed class ReadingMedia
{
    public int Id
    {
        get; set;
    }
    public int ReadingArticleId
    {
        get; set;
    }
    public string Key { get; set; } = "";
    public string SourceUrl { get; set; } = "";
    public string DescriptionUrl { get; set; } = "";
    public string StorageKey { get; set; } = "";
    public string ThumbnailKey { get; set; } = "";
    public string ContentType { get; set; } = "";
    public string Hash { get; set; } = "";
    public long Bytes
    {
        get; set;
    }
    public int Width
    {
        get; set;
    }
    public int Height
    {
        get; set;
    }
    public string AltText { get; set; } = "";
    public string Caption { get; set; } = "";
    public string Author { get; set; } = "";
    public string License { get; set; } = "";
    public string LicenseUrl { get; set; } = "";
    public string Status { get; set; } = "";
    public string Error { get; set; } = "";
}

public sealed class ReadingImportRun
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
    public int Inserted
    {
        get; set;
    }
    public int Updated
    {
        get; set;
    }
    public int Skipped
    {
        get; set;
    }
    public string ManifestJson { get; set; } = "{}";
}
