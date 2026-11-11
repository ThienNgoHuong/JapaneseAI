using JapaneseAI.DAL.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.DAL.Repositories.Interfaces
{
    public interface IVocabularyRepository
    {
        Task<List<Vocabulary>> SearchAsync(string keyword, CancellationToken cancellationToken = default);
        Task<Vocabulary?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

        Task<List<Vocabulary>> SearchDetailedAsync(string keyword, int limit, CancellationToken cancellationToken = default);
        Task<Vocabulary?> GetDetailedByIdAsync(int id, CancellationToken cancellationToken = default);
    }
}
