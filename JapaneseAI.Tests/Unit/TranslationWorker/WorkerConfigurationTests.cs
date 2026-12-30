using JapaneseAI.TranslationWorker.Services;
using Microsoft.Extensions.Configuration;

namespace JapaneseAI.Tests.Unit.TranslationWorker;
[Trait("Category", "Unit")]
public sealed class WorkerConfigurationTests
{
    [Theory]
    [InlineData("configured-test-key", "configured-test-key")]
    [InlineData("", "legacy-test-key")]
    [InlineData("   ", "legacy-test-key")]
    public void SharedKeyWinsAndBlankAllowsLegacyFallback(string configured, string expected)
    {
        var settings = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { { "Gemini:ApiKey", configured }, { "GEMINI_API_KEY", "legacy-test-key" }, { "Gemini:Model", "configured-model" }, { "GEMINI_MODEL", "legacy-model" } }).Build();
        Assert.Equal(expected, WorkerConfiguration.ApiKey(settings));
        Assert.Equal("configured-model", WorkerConfiguration.Model(settings));
    }
}
