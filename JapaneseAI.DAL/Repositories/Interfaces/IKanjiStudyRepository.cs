using JapaneseAI.DAL.Entities;
namespace JapaneseAI.DAL.Repositories.Interfaces;

public interface IKanjiStudyRepository
{
    Task<KanjiStudyDatabasePage> PageAsync(int level, string query, string sort, int offset, int limit, CancellationToken token);
    Task<(List<Vocabulary> Items, bool HasMore)> VocabularyAsync(string literal, int offset, int limit, CancellationToken token);
}

public sealed record KanjiStudyDatabasePage(List<Kanji> Items, int Total, Dictionary<int, int> Counts);
