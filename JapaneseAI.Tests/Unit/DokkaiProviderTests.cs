using System.Net;
using System.Text.Json;
using JapaneseAI.Api.Dokkai;
using JapaneseAI.BLL.DTOs.Dokkai;
using JapaneseAI.BLL.Services;
using Microsoft.Extensions.Configuration;

namespace JapaneseAI.Tests.Unit;
public class DokkaiProviderTests
{
    private sealed class Handler(string finish) : HttpMessageHandler
    {
        public JsonElement Body;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Body = JsonSerializer.Deserialize<JsonElement>(await request.Content!.ReadAsStringAsync(ct));
            var text = JsonSerializer.Serialize(DokkaiQualityTests.Content(5, "short", 80), new JsonSerializerOptions(JsonSerializerDefaults.Web));
            return new(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(new
                {
                    candidates = new[] { new { finishReason = finish, content = new { parts = new[] { new { text } } } } },
                    usageMetadata = new
                    {
                        promptTokenCount = 12,
                        candidatesTokenCount = 34
                    }
                }))
            };
        }
    }

    private sealed class Factory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, false);
    }

    private static GeminiDokkaiProvider Provider(HttpMessageHandler handler) =>
        new(new Factory(handler), new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { { "DokkaiAi:ApiKey", "fixture-not-real" } }).Build());
    [Theory]
    [InlineData(5)]
    [InlineData(4)]
    [InlineData(3)]
    [InlineData(2)]
    [InlineData(1)]
    public async Task SendsLevelRubricInSystemInstructionAndDataSeparately(int level)
    {
        using var handler = new Handler("STOP");
        var input = new LlmDokkaiRequest(level, "short", "CUSTOM_DATA_ONLY", 1, DokkaiPolicy.Length(level, "short"), ["REFERENCE_DATA_ONLY"]);
        var result = await Provider(handler).Generate("gemini-3.5-flash-lite", input, default);
        var body = handler.Body;
        var system = body.GetProperty("systemInstruction").GetProperty("parts")[0].GetProperty("text").GetString()!;
        Assert.Contains($"N{level}:", system);
        Assert.Contains("PURPOSEFUL DISTRACTORS", system);
        Assert.DoesNotContain("CUSTOM_DATA_ONLY", system);
        var data = body.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString()!;
        Assert.Contains("CUSTOM_DATA_ONLY", data);
        Assert.Contains("REFERENCE_DATA_ONLY", data);
        Assert.Equal(0.4, body.GetProperty("generationConfig").GetProperty("temperature").GetDouble());
        Assert.Equal(12000, body.GetProperty("generationConfig").GetProperty("maxOutputTokens").GetInt32());
        Assert.Equal(12, result.InputTokens);
    }

    [Theory]
    [InlineData("MAX_TOKENS")]
    [InlineData("SAFETY")]
    [InlineData("")]
    public async Task NonStopResponseIsRejected(string finish)
    {
        using var handler = new Handler(finish);
        var error = await Assert.ThrowsAsync<DokkaiProviderException>(() => Provider(handler).Generate("gemini-3.5-flash-lite", new(5, "short", "School", 1, 80, []), default));
        Assert.Equal(12L, error.Usage!.InputTokens);
        Assert.Equal(34L, error.Usage.OutputTokens);
    }

    private sealed class ErrorHandler(HttpStatusCode code, string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => Task.FromResult(new HttpResponseMessage(code) { Content = new StringContent(body) });
    }

    [Theory]
    [InlineData("User location is not supported for the API use.", "Request location is not supported")]
    [InlineData("Gemini API free tier is not available in your country.", "Free-tier availability restriction")]
    [InlineData("API key not valid. Please pass a valid API key.", "API key is invalid or expired")]
    [InlineData("Invalid response_schema configuration.", "Structured-output schema was rejected")]
    [InlineData("Billing must be enabled.", "billing prerequisite")]
    public async Task ProviderErrorsAreClassifiedWithoutPersistingRawResponse(string message, string expected)
    {
        var body = JsonSerializer.Serialize(new
        {
            error = new
            {
                status = "FAILED_PRECONDITION",
                message = message + " fixture-not-real SECRET_PROMPT",
                details = new[] { new { secret = "DO_NOT_PERSIST" } }
            }
        });
        using var handler = new ErrorHandler(HttpStatusCode.BadRequest, body);
        var error = await Assert.ThrowsAsync<DokkaiProviderException>(() => Provider(handler).Generate("gemini-3.5-flash-lite", new(5, "short", "School", 1, 80, []), default));
        Assert.Contains("Gemini HTTP 400 [FAILED_PRECONDITION]", error.Message);
        Assert.Contains(expected, error.Message);
        Assert.DoesNotContain("fixture-not-real", error.Message);
        Assert.DoesNotContain("SECRET_PROMPT", error.Message);
        Assert.DoesNotContain("DO_NOT_PERSIST", error.Message);
        Assert.False(error.Retryable);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, false)]
    [InlineData(HttpStatusCode.TooManyRequests, true)]
    [InlineData(HttpStatusCode.ServiceUnavailable, true)]
    public async Task ErrorDetailsDoNotChangeRetryPolicy(HttpStatusCode code, bool retryable)
    {
        using var handler = new ErrorHandler(code, "{\"error\":{\"status\":\"INVALID_ARGUMENT\",\"message\":\"arbitrary private input\"}}");
        var error = await Assert.ThrowsAsync<DokkaiProviderException>(() => Provider(handler).Generate("gemini-3.5-flash-lite", new(5, "short", "School", 1, 80, []), default));
        Assert.Equal(retryable, error.Retryable);
        Assert.DoesNotContain("arbitrary private input", error.Message);
    }

    [Theory]
    [InlineData("not JSON with fixture-not-real")]
    [InlineData("[]")]
    [InlineData("{\"error\":\"SECRET_PROMPT\"}")]
    [InlineData("{\"error\":{\"status\":\"SECRET_STATUS\",\"message\":\"SECRET_PROMPT\"}}")]
    public async Task MalformedAndUnknownErrorsFallBackToHttpStatus(string body)
    {
        using var handler = new ErrorHandler(HttpStatusCode.BadRequest, body);
        var error = await Assert.ThrowsAsync<DokkaiProviderException>(() => Provider(handler).Generate("gemini-3.5-flash-lite", new(5, "short", "School", 1, 80, []), default));
        Assert.Equal("Gemini HTTP 400", error.Message);
    }

    [Fact]
    public async Task OversizedErrorBodyIsNotPersisted()
    {
        using var handler = new ErrorHandler(HttpStatusCode.BadRequest, new string('x', 20000));
        var error = await Assert.ThrowsAsync<DokkaiProviderException>(() => Provider(handler).Generate("gemini-3.5-flash-lite", new(5, "short", "School", 1, 80, []), default));
        Assert.Equal("Gemini HTTP 400", error.Message);
    }
}
