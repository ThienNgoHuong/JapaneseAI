using JapaneseAI.BLL.DTOs;
using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.BLL.Interfaces
{
    public interface IKanjiService
    {
        Task<List<KanjiDto>> SearchAsync(
            string keyword,
            int limit = 20,
            CancellationToken cancellationToken = default,
            int offset = 0);
        Task<KanjiDto?> GetByLiteralAsync(string literal, CancellationToken cancellationToken = default);
    }
}
