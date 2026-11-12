using JapaneseAI.BLL.DTOs;
using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.BLL.Interfaces
{
    public interface IExampleSentenceService
    {
        Task<List<ExampleSentenceDto>> SearchAsync(string keyword, int limit = 5, CancellationToken cancellationToken = default);
    }
}
