using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.BLL.Interfaces
{
    public interface ITatoebaImportService
    {
        Task ImportAsync(string directoryPath, CancellationToken cancellationToken = default);
    }
}
