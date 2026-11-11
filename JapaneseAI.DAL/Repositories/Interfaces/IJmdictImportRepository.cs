using JapaneseAI.DAL.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.DAL.Repositories.Interfaces
{
    public interface IJmdictImportRepository
    {
        Task<int> SaveBatchAsync(List<Vocabulary> entries, CancellationToken cancellationToken = default);
    }
}
