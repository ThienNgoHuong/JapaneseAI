using JapaneseAI.DAL.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.DAL.Repositories.Interfaces
{
    public interface IExampleSentenceIndexImportRepository
    {
        Task<Dictionary<int, int>> GetSentenceIdsAsync(CancellationToken cancellationToken = default);

        Task<HashSet<int>> GetIndexedSentenceIdsAsync(CancellationToken cancellationToken = default);

        Task SaveBatchAsync(List<ExampleSentenceIndex> indices, CancellationToken cancellationToken = default);
    }
}
