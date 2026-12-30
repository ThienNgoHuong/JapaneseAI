using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Entities;
using Microsoft.EntityFrameworkCore;

namespace JapaneseAI.ScriptsImporter;
public sealed record AudioManifest(int Version, List<KanaCharacter> Characters, List<ScriptAudio> Audios);
public sealed record ScriptsImportResult(int Inserted, int Updated, int Skipped);
public static partial class ScriptsImportService
{
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    [GeneratedRegex(@"^(originals/[a-f0-9]{64}\.(ogg|oga|mp3)|playback/[a-f0-9]{64}\.mp3)$")]
    private static partial Regex KeyPattern();
    public static string MediaPath(string root, string key)
    {
        if (!KeyPattern().IsMatch(key))
            throw new InvalidDataException("Invalid audio storage key.");
        return Path.Combine(Path.GetFullPath(root), key.Replace('/', Path.DirectorySeparatorChar));
    }

    public static async Task<AudioManifest> ReadAsync(string path, string mediaRoot)
    {
        var manifest = JsonSerializer.Deserialize<AudioManifest>(await File.ReadAllTextAsync(path, Encoding.UTF8), JsonOptions) ?? throw new InvalidDataException("Empty audio manifest.");
        if (manifest.Version != 1 || manifest.Audios.Count is < 1 or > 71 || manifest.Characters.Count != 142 || manifest.Audios.Select(a => a.Key).Distinct().Count() != manifest.Audios.Count || manifest.Characters.Select(c => (c.Script, c.Symbol)).Distinct().Count() != 142)
            throw new InvalidDataException("The kana catalog requires 142 unique characters and 1-71 downloaded sounds.");
        var keys = manifest.Characters.Select(c => c.SoundKey).ToHashSet();
        if (keys.Count != 71 || manifest.Audios.Any(a => !keys.Contains(a.Key)))
            throw new InvalidDataException("Unknown audio sound key.");
        foreach (var c in manifest.Characters)
            if (c.Script is not ("hiragana" or "katakana") || c.Group is not ("basic" or "voiced" or "semivoiced") || c.Symbol.Length != 1 || c.Column is < 0 or > 4 || !keys.Contains(c.SoundKey))
                throw new InvalidDataException("Invalid kana mapping.");
        foreach (var a in manifest.Audios)
        {
            if (!HasAllowedSource(a) || string.IsNullOrWhiteSpace(a.Author) || a.Duration is < .1 or > 12)
                throw new InvalidDataException("Invalid audio license/source metadata.");
            var original = MediaPath(mediaRoot, a.OriginalKey);
            var playback = MediaPath(mediaRoot, a.PlaybackKey);
            if (!File.Exists(original) || !File.Exists(playback) || new FileInfo(playback).Length != a.Bytes || Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(original))).ToLowerInvariant() != a.OriginalHash || Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(playback))).ToLowerInvariant() != a.PlaybackHash)
                throw new InvalidDataException("Missing/corrupt audio: " + a.Key);
        }

        return manifest;
    }

    public static bool HasAllowedSource(ScriptAudio audio)
    {
        if (!Uri.TryCreate(audio.SourceUrl, UriKind.Absolute, out var uri) || uri.Scheme != "https" || !string.IsNullOrEmpty(uri.UserInfo) || !uri.IsDefaultPort || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
            return false;
        if (uri.Host == "commons.wikimedia.org")
            return audio.License is "Public domain" or "CC0";
        if (audio.License != "GPL-3.0 (repository)" || !Regex.IsMatch(audio.SourceRevision, @"\A[a-f0-9]{40}\z") || !Regex.IsMatch(audio.SourceFile, @"\Aaudio/2/[a-z]+\.mp3\z"))
            return false;
        var prefix = "https://github.com/Kuuuube/kana-quiz-sounds/blob/" + audio.SourceRevision + "/";
        return audio.SourceUrl == prefix + audio.SourceFile && audio.LicenseUrl == prefix + "LICENSE";
    }

    public static async Task<ScriptsImportResult> ImportAsync(JapaneseAIDbContext db, AudioManifest manifest)
    {
        if (db.Database.GetDbConnection().Database != "japanese_ai_test_db")
            throw new InvalidOperationException("Scripts writes are restricted to the test database.");
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var audios = await db.ScriptAudios.ToDictionaryAsync(a => a.Key);
        var existing = await db.KanaCharacters.ToDictionaryAsync(c => (c.Script, c.Symbol));
        int inserted = 0, updated = 0, skipped = 0;
        foreach (var input in manifest.Audios)
        {
            if (!audios.TryGetValue(input.Key, out var a))
            {
                a = new()
                {
                    Key = input.Key
                };
                db.Add(a);
                audios.Add(a.Key, a);
                inserted++;
            }
            else if (a.PlaybackHash != input.PlaybackHash)
                updated++;
            else
                skipped++;
            if (a.OriginalHash != input.OriginalHash)
                a.QualityStatus = "PendingHumanReview";
            a.OriginalKey = input.OriginalKey;
            a.PlaybackKey = input.PlaybackKey;
            a.OriginalHash = input.OriginalHash;
            a.PlaybackHash = input.PlaybackHash;
            a.Bytes = input.Bytes;
            a.Duration = input.Duration;
            a.SourceUrl = input.SourceUrl;
            a.SourceFile = input.SourceFile;
            a.SourceRevision = input.SourceRevision;
            a.Author = input.Author;
            a.License = input.License;
            a.LicenseUrl = input.LicenseUrl;
        }

        foreach (var input in manifest.Characters)
        {
            if (!existing.TryGetValue((input.Script, input.Symbol), out var c))
            {
                c = new()
                {
                    Script = input.Script,
                    Symbol = input.Symbol
                };
                db.Add(c);
                inserted++;
            }

            c.SoundKey = input.SoundKey;
            c.Audio = audios.GetValueOrDefault(input.SoundKey);
            c.Romaji = input.Romaji;
            c.Group = input.Group;
            c.Row = input.Row;
            c.RowOrder = input.RowOrder;
            c.Column = input.Column;
            c.SortOrder = input.SortOrder;
            c.Note = input.Note;
        }

        db.ScriptImportRuns.Add(new()
        {
            CompletedAt = DateTimeOffset.UtcNow,
            AudioCount = manifest.Audios.Count,
            CharacterCount = manifest.Characters.Count,
            ManifestHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(manifest, JsonOptions)))),
            Inserted = inserted,
            Updated = updated
        });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return new(inserted, updated, skipped);
    }
}
