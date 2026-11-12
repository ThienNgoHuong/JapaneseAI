using JapaneseAI.DAL.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.DAL.Repositories.Interfaces
{
    public interface IKanjiRepository
    {
        Task<List<Kanji>> SearchAsync(string keyword, int limit, CancellationToken cancellationToken = default);

        Task<Kanji?> GetByLiteralAsync(string literal, CancellationToken cancellationToken = default);

    }
}
