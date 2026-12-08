using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.BLL.Interfaces
{
    public interface ITatoebaImportService
    {
        Task ImportEnglishAsync(string directoryPath, CancellationToken cancellationToken = default);

        Task ImportAsync(string directoryPath, CancellationToken cancellationToken = default);
    }
}
