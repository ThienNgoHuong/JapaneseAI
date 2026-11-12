namespace JapaneseAI.BLL.Interfaces;

public interface IJapaneseIndexImportService
{
    Task ImportAsync(string filePath, CancellationToken cancellationToken = default);
}