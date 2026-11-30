using JapaneseAI.BLL.DTOs.Scripts;
namespace JapaneseAI.BLL.Interfaces;
public interface IScriptService { Task<KanaPageDto> KanaAsync(string script,CancellationToken token); }
