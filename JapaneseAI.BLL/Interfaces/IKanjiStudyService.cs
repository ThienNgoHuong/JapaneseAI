using JapaneseAI.BLL.DTOs;

namespace JapaneseAI.BLL.Interfaces;
public interface IKanjiStudyService
{
    Task<KanjiStudyPage> PageAsync(int level, string? query, string sort, int offset, int limit, CancellationToken token);
    Task<KanjiStudyWords> VocabularyAsync(string literal, int offset, int limit, CancellationToken token);
}
