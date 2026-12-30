using System.Net.Http.Json;
using JapaneseAI.BLL.DTOs.AiUsage;
using System.Text.Json;
using System.Text.Json.Nodes;
using JapaneseAI.BLL.DTOs.Dokkai;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.BLL.Services;

namespace JapaneseAI.Api.Dokkai;
public sealed class GeminiDokkaiProvider : IDokkaiLlm
{
    private readonly IHttpClientFactory _clients;
    private readonly IConfiguration _configuration;
    public GeminiDokkaiProvider(IHttpClientFactory clients, IConfiguration configuration)
    {
        _clients = clients;
        _configuration = configuration;
    }

    public async Task<LlmDokkaiResult> Generate(string model, LlmDokkaiRequest input, CancellationToken ct)
    {
        var allowed = _configuration.GetSection("DokkaiAi:AllowedModels").Get<string[]>() ?? ["gemini-3.5-flash-lite"];
        if (!allowed.Contains(model))
            throw new DokkaiProviderException("Model is not allowed by server configuration.", false);
        var key = _configuration["DokkaiAi:ApiKey"];
        if (string.IsNullOrWhiteSpace(key))
            throw new DokkaiProviderException("Configure DokkaiAi:ApiKey on the server.", false);
        var prompt = DokkaiPrompt.Build(input.Level, input.Kind, input.Length);
        if (input.ValidationFeedback is not null)
            prompt += "\nLENGTH CORRECTION: " + input.ValidationFeedback;
        var schema = JsonSerializer.Deserialize<JsonElement>("""{"type":"OBJECT","properties":{"title":{"type":"STRING"},"passages":{"type":"ARRAY","items":{"type":"STRING"}},"questions":{"type":"ARRAY","items":{"type":"OBJECT","properties":{"prompt":{"type":"STRING"},"options":{"type":"ARRAY","items":{"type":"STRING"}},"correct":{"type":"INTEGER"},"explanationVi":{"type":"STRING"},"explanationEn":{"type":"STRING"},"evidence":{"type":"STRING"}},"required":["prompt","options","correct","explanationVi","explanationEn","evidence"]}}},"required":["passages","questions"]}""");
        var constrained = JsonNode.Parse(schema.GetRawText())!;
        constrained["properties"]!["passages"]!["minItems"] = input.Kind == "integrated" ? 2 : 1;
        constrained["properties"]!["passages"]!["maxItems"] = input.Kind == "integrated" ? 2 : 1;
        constrained["properties"]!["questions"]!["minItems"] = input.Questions;
        constrained["properties"]!["questions"]!["maxItems"] = input.Questions;
        constrained["properties"]!["questions"]!["items"]!["properties"]!["options"]!["minItems"] = 4;
        constrained["properties"]!["questions"]!["items"]!["properties"]!["options"]!["maxItems"] = 4;
        schema = JsonSerializer.SerializeToElement(constrained);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(model)}:generateContent");
        request.Headers.Add("x-goog-api-key", key);
        request.Content = JsonContent.Create(new
        {
            systemInstruction = new
            {
                parts = new[] { new { text = prompt } }
            },
            contents = new[] { new { role = "user", parts = new[] { new { text = JsonSerializer.Serialize(input) } } } },
            generationConfig = new
            {
                responseMimeType = "application/json",
                responseSchema = schema,
                maxOutputTokens = 12000,
                temperature = 0.4
            }
        });
        using var response = await _clients.CreateClient("DokkaiGemini").SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            var code = (int)response.StatusCode;
            var delay = (int)Math.Clamp(response.Headers.RetryAfter?.Delta?.TotalSeconds ?? 30, 1, 86400);
            var diagnostic = await GeminiErrorDiagnostic.Describe(response.Content, code, ct);
            throw new DokkaiProviderException(diagnostic, code == 429 || code >= 500, delay)
            {
                Usage = new AiProviderUsage(Model: model, HttpStatus: code)
            };
        }

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
            throw new DokkaiProviderException("Invalid provider response envelope.", true);
        int? Token(string name) =>
            root.TryGetProperty("usageMetadata", out var u) && u.TryGetProperty(name, out var value) && value.TryGetInt32(out var n) ? n : null;
        var usage = new AiProviderUsage(Model: root.TryGetProperty("modelVersion", out var mv) ? mv.GetString() : model, RequestId: root.TryGetProperty("responseId", out var rid) ? rid.GetString() : null, InputTokens: Token("promptTokenCount"), OutputTokens: Token("candidatesTokenCount"), ThinkingTokens: Token("thoughtsTokenCount"), CachedTokens: Token("cachedContentTokenCount"), HttpStatus: (int)response.StatusCode);
        try
        {
            if (!root.TryGetProperty("candidates", out var candidates) || candidates.ValueKind != JsonValueKind.Array || candidates.GetArrayLength() == 0)
                throw new DokkaiProviderException("Provider returned no candidate.", false);
            var candidate = candidates[0];
            var finish = candidate.TryGetProperty("finishReason", out var f) ? f.GetString() : null;
            if (finish != "STOP")
                throw new DokkaiProviderException($"Provider response did not finish: {finish ?? "missing finishReason"}.", finish == "MAX_TOKENS");
            var text = string.Concat(candidate.GetProperty("content").GetProperty("parts").EnumerateArray().Where(x => x.TryGetProperty("text", out _)).Select(x => x.GetProperty("text").GetString()));
            var content = JsonSerializer.Deserialize<DokkaiContent>(text, new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? throw new JsonException();
            return new(content, Token("promptTokenCount"), Token("candidatesTokenCount"), Token("thoughtsTokenCount"), usage);
        }
        catch (DokkaiProviderException e)
        {
            e.Usage = usage;
            throw;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException)
        {
            throw new DokkaiProviderException("Invalid provider JSON or missing required fields.", true)
            {
                Usage = usage
            };
        }
    }
}

public sealed class DokkaiWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<DokkaiWorker> _logger;
    private readonly int _lanes;
    private readonly TimeSpan _pollInterval;
    public DokkaiWorker(IServiceScopeFactory scopes, ILogger<DokkaiWorker> logger, IConfiguration configuration)
    {
        _scopes = scopes;
        _logger = logger;
        _lanes = Math.Clamp(configuration.GetValue<int>("DokkaiWorker:Lanes", 10), 1, 10);
        _pollInterval = TimeSpan.FromSeconds(Math.Clamp(configuration.GetValue<int>("DokkaiWorker:PollIntervalSeconds", 2), 1, 60));
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken) => Task.WhenAll(Enumerable.Range(0, _lanes).Select(_ => Lane(stoppingToken)));
    private async Task Lane(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<IDokkaiService>().Process(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception e)
            {
                _logger.LogWarning("Dokkai scheduler unavailable ({Type}); retrying without logging request data.", e.GetType().Name);
            }

            await Task.Delay(_pollInterval, stoppingToken);
        }
    }
}
