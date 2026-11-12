using JapaneseAI.DAL.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.DAL.Repositories.Interfaces
{
    public interface IExampleSentenceRepository
    {
        Task<List<ExampleSentence>> SearchAsync(string keyword, int limit, CancellationToken cancellationToken);
    }
}
