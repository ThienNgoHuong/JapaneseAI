using JapaneseAI.BLL.DTOs.Scripts;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.DAL.Repositories.Interfaces;
namespace JapaneseAI.BLL.Services;
public sealed class ScriptService(IScriptRepository repository):IScriptService
{
    public async Task<KanaPageDto> KanaAsync(string script,CancellationToken token)
    {
        if(script is not ("hiragana" or "katakana"))throw new ArgumentException("Supported scripts: hiragana, katakana.");
        var items=await repository.KanaAsync(script,token);
        return new(script,items.Select(c=>new KanaCharacterDto(c.Id,c.Symbol,c.SoundKey,c.Romaji,c.Group,c.Row,c.RowOrder,c.Column,c.Note,
            c.Audio is null ? null : new(c.Audio.Id,$"/api/scripts/audio/{c.Audio.Id}?v={c.Audio.PlaybackHash[..12]}",c.Audio.Duration,c.Audio.Author,c.Audio.SourceUrl,c.Audio.License,c.Audio.LicenseUrl))).ToList());
    }
}
