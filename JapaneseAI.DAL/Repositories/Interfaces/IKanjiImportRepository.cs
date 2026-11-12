using JapaneseAI.DAL.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.DAL.Repositories.Interfaces
{
    public interface IKanjiImportRepository
    {
        Task<HashSet<string>> GetExistingLiteralsAsync(CancellationToken cancellationToken = default);
        Task SaveBatchAsync(List<Kanji> kanjis, CancellationToken cancellationToken = default);


    }
}
