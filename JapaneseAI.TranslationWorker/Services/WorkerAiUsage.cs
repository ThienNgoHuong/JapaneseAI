using JapaneseAI.BLL.Interfaces;
using JapaneseAI.BLL.Services;
using JapaneseAI.DAL.Context;
using JapaneseAI.DAL.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace JapaneseAI.TranslationWorker.Services;
public static class WorkerAiUsage
{
    public static IAiUsageService Create(IConfiguration configuration)
    {
        var connection = configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Configure the worker database for usage accounting.");
        return Create(connection);
    }

    public static IAiUsageService Create(string connection)
    {
        var options = new DbContextOptionsBuilder<JapaneseAIDbContext>().UseNpgsql(connection).Options;
        return new AiUsageService(new AiUsageRepository(options), TimeProvider.System, new UsageLogger());
    }

    private sealed class UsageLogger : ILogger<AiUsageService>
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;
        public bool IsEnabled(LogLevel level) => level >= LogLevel.Warning;
        public void Log<TState>(
            LogLevel level,
            EventId id,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(level))
                Console.Error.WriteLine("[AI USAGE] " + formatter(state, exception));
        }
    }
}
