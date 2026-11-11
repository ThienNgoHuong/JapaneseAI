using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.BLL.Interfaces
{
    public interface IJmdictImportService
    {
        Task<int> ImportAsync(string filePath, CancellationToken cancellationToken = default);
    }
}
