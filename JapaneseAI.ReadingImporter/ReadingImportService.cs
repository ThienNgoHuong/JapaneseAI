using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.ReadingImporter;
public sealed record SourceInput(string Key, string Name, string Website, string License, string LicenseUrl);
public sealed record SectionInput(string Heading, JsonElement Blocks);
public sealed record ArticleInput(
    string Source,
    string SourceKey,
    string Title,
    string Author,
    string Topic,
    string Summary,
    string SourceUrl,
    string Revision,
    string ContentHash,
    string Attribution,
    string Credits,
    int CharacterCount,
    List<SectionInput> Sections,
    List<ReadingMedia> Media);
public sealed record ReadingManifest(int Version, List<SourceInput> Sources, List<ArticleInput> Articles);
public sealed record ImportResult(int Inserted, int Updated, int Skipped);
public static partial class ReadingImportService
{
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    [GeneratedRegex(@"^(aozora|digital-agency|wikipedia)/[a-f0-9]{64}/(original\.(jpg|png|webp)|thumb\.webp)$")]
    private static partial Regex MediaKeyPattern();
    public static string ResolveMediaPath(string root, string key)
    {
        if (!MediaKeyPattern().IsMatch(key))
            throw new InvalidDataException("Invalid local media key.");
        return Path.Combine(Path.GetFullPath(root), key.Replace('/', Path.DirectorySeparatorChar));
    }

    public static async Task<ReadingManifest> ReadAsync(string file, string mediaRoot)
    {
        var input = JsonSerializer.Deserialize<ReadingManifest>(await File.ReadAllTextAsync(file, Encoding.UTF8), JsonOptions) ?? throw new InvalidDataException("Empty reading manifest.");
        if (input.Version != 1 || input.Articles.Count == 0 || input.Sources.Count == 0)
            throw new InvalidDataException("Unsupported/empty reading manifest.");
        var sources = input.Sources.Select(s => s.Key).ToHashSet();
        if (sources.Count != input.Sources.Count || sources.Any(s => s is not ("aozora" or "digital-agency" or "wikipedia")) || input.Articles.Select(a => (a.Source, a.SourceKey)).Distinct().Count() != input.Articles.Count)
            throw new InvalidDataException("Duplicate or invalid source/article keys.");
        foreach (var a in input.Articles)
        {
            if (!sources.Contains(a.Source) || string.IsNullOrWhiteSpace(a.SourceKey) || a.SourceKey.Length > 500 || string.IsNullOrWhiteSpace(a.Title) || a.Title.Length > 1000 || a.CharacterCount < 1 || a.Sections.Count == 0 || string.IsNullOrWhiteSpace(a.Attribution) || !Uri.TryCreate(a.SourceUrl, UriKind.Absolute, out var url) || url.Scheme != "https" || a.Sections.Any(s => s.Blocks.ValueKind != JsonValueKind.Array) || a.Media.Select(m => m.Key).Distinct().Count() != a.Media.Count)
                throw new InvalidDataException("Invalid article content or metadata.");
            foreach (var m in a.Media)
            {
                if (m.Status != "Downloaded")
                    continue;
                if (string.IsNullOrWhiteSpace(m.License) || string.IsNullOrWhiteSpace(m.Author) || m.ContentType is not ("image/jpeg" or "image/png" or "image/webp"))
                    throw new InvalidDataException("Missing image attribution or unsupported image type.");
                var path = ResolveMediaPath(mediaRoot, m.StorageKey);
                var thumb = ResolveMediaPath(mediaRoot, m.ThumbnailKey);
                if (!File.Exists(path) || !File.Exists(thumb) || new FileInfo(path).Length != m.Bytes || Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(path))).ToLowerInvariant() != m.Hash)
                    throw new InvalidDataException("Missing/corrupt local image: " + m.Key);
            }
        }

        return input;
    }

    public static async Task<ImportResult> ImportAsync(JapaneseAIDbContext db, ReadingManifest manifest)
    {
        if (db.Database.GetDbConnection().Database != "japanese_ai_test_db")
            throw new InvalidOperationException("Reading import is restricted to the test database.");
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var sourceMap = await db.ReadingSources.ToDictionaryAsync(s => s.Key);
        foreach (var s in manifest.Sources)
        {
            if (!sourceMap.TryGetValue(s.Key, out var entity))
            {
                entity = new ReadingSource
                {
                    Key = s.Key
                };
                db.Add(entity);
                sourceMap.Add(s.Key, entity);
            }

            entity.Name = s.Name;
            entity.Website = s.Website;
            entity.License = s.License;
            entity.LicenseUrl = s.LicenseUrl;
        }

        await db.SaveChangesAsync();
        int inserted = 0, updated = 0, skipped = 0;
        foreach (var input in manifest.Articles)
        {
            var source = sourceMap[input.Source];
            var article = await db.ReadingArticles.Include(a => a.Sections).Include(a => a.Media).AsSplitQuery().SingleOrDefaultAsync(a => a.ReadingSourceId == source.Id && a.SourceKey == input.SourceKey);
            if (article?.ContentHash == input.ContentHash)
            {
                skipped++;
                continue;
            }

            if (article is null)
            {
                article = new()
                {
                    Source = source,
                    SourceKey = input.SourceKey
                };
                db.Add(article);
                inserted++;
            }
            else
            {
                db.RemoveRange(article.Sections);
                db.RemoveRange(article.Media);
                article.Sections.Clear();
                article.Media.Clear();
                await db.SaveChangesAsync();
                updated++;
            }

            article.Title = input.Title;
            article.Author = input.Author;
            article.Topic = input.Topic;
            article.Summary = input.Summary;
            article.SourceUrl = input.SourceUrl;
            article.Revision = input.Revision;
            article.ContentHash = input.ContentHash;
            article.Attribution = input.Attribution;
            article.Credits = input.Credits;
            article.CharacterCount = input.CharacterCount;
            article.ImportedAt = DateTimeOffset.UtcNow;
            article.Sections = input.Sections.Select((s, i) => new ReadingSection { Heading = s.Heading, SortOrder = i, BlocksJson = s.Blocks.GetRawText() }).ToList();
            article.Media = input.Media.Select(m => new ReadingMedia { Key = m.Key, SourceUrl = m.SourceUrl, DescriptionUrl = m.DescriptionUrl, StorageKey = m.StorageKey, ThumbnailKey = m.ThumbnailKey, ContentType = m.ContentType, Hash = m.Hash, Bytes = m.Bytes, Width = m.Width, Height = m.Height, AltText = m.AltText, Caption = m.Caption, Author = m.Author, License = m.License, LicenseUrl = m.LicenseUrl, Status = m.Status, Error = m.Error }).ToList();
        }

        var json = JsonSerializer.Serialize(manifest, JsonOptions);
        db.ReadingImportRuns.Add(new()
        {
            CompletedAt = DateTimeOffset.UtcNow,
            ManifestHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json))),
            Inserted = inserted,
            Updated = updated,
            Skipped = skipped,
            ManifestJson = JsonSerializer.Serialize(new
            {
                manifest.Version,
                Articles = manifest.Articles.Select(a => new { a.Source, a.SourceKey, a.Revision, a.ContentHash })
            }, JsonOptions)
        });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return new(inserted, updated, skipped);
    }
}
