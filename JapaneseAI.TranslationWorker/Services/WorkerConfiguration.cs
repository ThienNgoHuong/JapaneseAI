using Microsoft.Extensions.Configuration;

namespace JapaneseAI.TranslationWorker.Services;
public static class WorkerConfiguration
{
    public static IConfigurationRoot Load()
    {
        string? shared = null;
        foreach (var start in new[]
        {
            Directory.GetCurrentDirectory(),
            AppContext.BaseDirectory
        }

        )
        {
            for (var directory = new DirectoryInfo(start); directory is not null; directory = directory.Parent)
            {
                var candidate = Path.Combine(directory.FullName, "JapaneseAI.Api", "appsettings.json");
                if (!File.Exists(candidate))
                    continue;
                shared = candidate;
                break;
            }

            if (shared is not null)
                break;
        }

        return new ConfigurationBuilder().AddJsonFile(shared ?? Path.Combine(Directory.GetCurrentDirectory(), "appsettings.json"), optional: true).AddEnvironmentVariables().Build();
    }

    public static string? ApiKey(IConfiguration configuration) => Value(configuration, "Gemini:ApiKey", "GEMINI_API_KEY");
    public static string? Model(IConfiguration configuration) => Value(configuration, "Gemini:Model", "GEMINI_MODEL");
    private static string? Value(IConfiguration configuration, string primary, string legacy) =>
        !string.IsNullOrWhiteSpace(configuration[primary]) ? configuration[primary] : configuration[legacy];
}
