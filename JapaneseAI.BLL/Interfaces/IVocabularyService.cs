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
    }
}
