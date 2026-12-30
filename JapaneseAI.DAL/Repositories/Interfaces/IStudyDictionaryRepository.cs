using JapaneseAI.DAL.Entities;

namespace JapaneseAI.DAL.Repositories.Interfaces;
public sealed record LearningCandidate(
    string Kind,
    string SourceId,
    string Word,
    string Reading,
    string[] Vietnamese,
    string[] English,
    int? Level);
public interface IStudyDictionaryRepository
{
    Task<List<LearningCandidate>> CandidatesAsync(string subject, int? level, int limit, CancellationToken ct);
    Task<LearningCandidate?> CandidateAsync(string kind, string sourceId, CancellationToken ct);
    Task<List<LearningCandidate>> CandidatesByIdsAsync(string kind, IEnumerable<string> sourceIds, CancellationToken ct);
}
