using JapaneseAI.DAL.Entities;

namespace JapaneseAI.DAL.Repositories.Interfaces;
public interface IScriptRepository
{
    Task<List<KanaCharacter>> KanaAsync(string script, CancellationToken token);
    Task<ScriptAudio?> AudioAsync(int id, CancellationToken token);
}
