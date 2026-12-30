using JapaneseAI.BLL.DTOs.Scripts;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.DAL.Repositories.Interfaces;

namespace JapaneseAI.BLL.Services;
public sealed class ScriptService : IScriptService
{
    private readonly IScriptRepository _repository;
    public ScriptService(IScriptRepository repository)
    {
        _repository = repository;
    }

    public async Task<JapaneseAI.BLL.DTOs.MediaFileDto?> AudioAsync(int id, CancellationToken token)
    {
        if (id <= 0)
            return null;
        var audio = await _repository.AudioAsync(id, token);
        return audio is null ? null : new(audio.PlaybackKey, "audio/mpeg");
    }

    public async Task<KanaPageDto> KanaAsync(string script, CancellationToken token)
    {
        if (script is not ("hiragana" or "katakana"))
            throw new ArgumentException("Supported scripts: hiragana, katakana.");
        var items = await _repository.KanaAsync(script, token);
        return new(script, items.Select(c => new KanaCharacterDto(c.Id, c.Symbol, c.SoundKey, c.Romaji, c.Group, c.Row, c.RowOrder, c.Column, c.Note, c.Audio is null ? null : new(c.Audio.Id, $"/api/scripts/audio/{c.Audio.Id}?v={c.Audio.PlaybackHash[..12]}", c.Audio.Duration, c.Audio.Author, c.Audio.SourceUrl, c.Audio.License, c.Audio.LicenseUrl))).ToList());
    }
}
