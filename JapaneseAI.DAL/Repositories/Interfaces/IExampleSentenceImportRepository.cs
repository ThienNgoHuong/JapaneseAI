using JapaneseAI.DAL.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.DAL.Repositories.Interfaces
{
    public interface IExampleSentenceImportRepository
    {
        Task<HashSet<int>> GetExistingTatoebaIdsAsync(CancellationToken cancellationToken = default);
        Task<int> UpsertEnglishAsync(
            IReadOnlyDictionary<int, Dictionary<int, string>> translations,
            CancellationToken cancellationToken = default);
        Task SaveBatchAsync(List<ExampleSentence> sentences, CancellationToken cancellation = default);
    }
}
