using JapaneseAI.BLL.DTOs.Vocabulary;
using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.BLL.Interfaces
{
    public interface IVocabularyService
    {
        Task<List<VocabularyResponse>> SearchAsync(string keyword, CancellationToken cancellationToken = default);
        Task<VocabularyResponse?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
        Task<List<VocabularySearchResponse>> SearchDetailedAsync(
            string keyword,
            int limit = 20,
            CancellationToken cancellationToken = default,
            int offset = 0);
        Task<List<VocabularySearchResponse>> GetRelatedAsync(
            int vocabularyId,
            int limit = 11,
            int offset = 0,
            CancellationToken cancellationToken = default);
        Task<VocabularySearchResponse?> GetDetailedByIdAsync(int id, CancellationToken cancellationToken = default);
    }
}
