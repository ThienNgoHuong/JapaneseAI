using JapaneseAI.BLL.DTOs.Scripts;

namespace JapaneseAI.BLL.Interfaces;
public interface IScriptService
{
    Task<JapaneseAI.BLL.DTOs.MediaFileDto?> AudioAsync(int id, CancellationToken token);
    Task<KanaPageDto> KanaAsync(string script, CancellationToken token);
}
