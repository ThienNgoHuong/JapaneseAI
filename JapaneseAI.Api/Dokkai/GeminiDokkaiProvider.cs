using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using JapaneseAI.BLL.DTOs.AiUsage;
using JapaneseAI.BLL.DTOs.Dokkai;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.BLL.Services;

namespace JapaneseAI.Api.Dokkai;
public sealed class GeminiDokkaiProvider : ISplitStageDokkaiLlm
{
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);
    private readonly IHttpClientFactory _clients;
    private readonly IConfiguration _configuration;

    public GeminiDokkaiProvider(IHttpClientFactory clients, IConfiguration configuration)
    {
        _clients = clients;
        _configuration = configuration;
    }

    private (string Model, string ApiKey) ResolveCredentials(string requestedModel, string kind)
    {
        var allowed = _configuration.GetSection("DokkaiAi:AllowedModels").Get<string[]>() ?? ["gemini-3.5-flash-lite"];
        var model = requestedModel;
        if (DokkaiPolicy.IsSplitStageKind(kind))
        {
            var hardModel = _configuration["DokkaiAi:HardModel"]?.Trim();
            if (!string.IsNullOrEmpty(hardModel) && allowed.Contains(hardModel))
                model = hardModel;
        }

        if (!allowed.Contains(model))
            throw new DokkaiProviderException("Model is not allowed by server configuration.", false);
        var key = _configuration["DokkaiAi:ApiKey"];
        if (string.IsNullOrWhiteSpace(key))
            throw new DokkaiProviderException("Configure DokkaiAi:ApiKey on the server.", false);
        return (model, key);
    }

    private static JsonObject QuestionItemSchema() => new()
    {
        ["type"] = "OBJECT",
        ["properties"] = new JsonObject
        {
            ["prompt"] = new JsonObject { ["type"] = "STRING" },
            ["evidence"] = new JsonObject { ["type"] = "STRING" },
            ["options"] = new JsonObject
            {
                ["type"] = "ARRAY",
                ["items"] = new JsonObject { ["type"] = "STRING" },
                ["minItems"] = 4,
                ["maxItems"] = 4
            },
            ["correct"] = new JsonObject
            {
                ["type"] = "INTEGER",
                ["minimum"] = 0,
                ["maximum"] = 3
            },
            ["explanationVi"] = new JsonObject { ["type"] = "STRING" },
            ["explanationEn"] = new JsonObject { ["type"] = "STRING" }
        },
        ["required"] = new JsonArray("prompt", "evidence", "options", "correct", "explanationVi", "explanationEn"),
        ["propertyOrdering"] = new JsonArray("prompt", "evidence", "options", "correct", "explanationVi", "explanationEn")
    };

    private static JsonElement BuildFullSchema(string kind, int questionCount)
    {
        var docCount = kind == "integrated" ? 2 : 1;
        var root = new JsonObject
        {
            ["type"] = "OBJECT",
            ["properties"] = new JsonObject
            {
                ["title"] = new JsonObject { ["type"] = "STRING" },
                ["passages"] = new JsonObject
                {
                    ["type"] = "ARRAY",
                    ["items"] = new JsonObject { ["type"] = "STRING" },
                    ["minItems"] = docCount,
                    ["maxItems"] = docCount
                },
                ["questions"] = new JsonObject
                {
                    ["type"] = "ARRAY",
                    ["items"] = QuestionItemSchema(),
                    ["minItems"] = questionCount,
                    ["maxItems"] = questionCount
                }
            },
            ["required"] = new JsonArray("title", "passages", "questions"),
            ["propertyOrdering"] = new JsonArray("title", "passages", "questions")
        };
        return JsonSerializer.SerializeToElement(root);
    }

    private static JsonElement BuildPassagesSchema(string kind)
    {
        var docCount = kind == "integrated" ? 2 : 1;
        var root = new JsonObject
        {
            ["type"] = "OBJECT",
            ["properties"] = new JsonObject
            {
                ["title"] = new JsonObject { ["type"] = "STRING" },
                ["passages"] = new JsonObject
                {
                    ["type"] = "ARRAY",
                    ["items"] = new JsonObject { ["type"] = "STRING" },
                    ["minItems"] = docCount,
                    ["maxItems"] = docCount
                }
            },
            ["required"] = new JsonArray("title", "passages"),
            ["propertyOrdering"] = new JsonArray("title", "passages")
        };
        return JsonSerializer.SerializeToElement(root);
    }

    private static JsonElement BuildQuestionsSchema(int questionCount)
    {
        var root = new JsonObject
        {
            ["type"] = "OBJECT",
            ["properties"] = new JsonObject
            {
                ["questions"] = new JsonObject
                {
                    ["type"] = "ARRAY",
                    ["items"] = QuestionItemSchema(),
                    ["minItems"] = questionCount,
                    ["maxItems"] = questionCount
                }
            },
            ["required"] = new JsonArray("questions"),
            ["propertyOrdering"] = new JsonArray("questions")
        };
        return JsonSerializer.SerializeToElement(root);
    }

    private JsonObject BuildGenerationConfig(JsonElement schema, double temperature, int maxOutputTokens)
    {
        var cfg = new JsonObject
        {
            ["responseMimeType"] = "application/json",
            ["responseSchema"] = JsonNode.Parse(schema.GetRawText()),
            ["maxOutputTokens"] = maxOutputTokens,
            ["temperature"] = temperature
        };
        var thinkingBudget = _configuration.GetValue<int?>("DokkaiAi:ThinkingBudget");
        if (thinkingBudget.HasValue && thinkingBudget.Value >= 0)
        {
            cfg["thinkingConfig"] = new JsonObject
            {
                ["thinkingBudget"] = thinkingBudget.Value
            };
        }

        return cfg;
    }

    private async Task<(T Payload, int? InputTokens, int? OutputTokens, int? ThinkingTokens, AiProviderUsage Usage)> InvokeGemini<T>(
        string model,
        string key,
        string systemPrompt,
        string userText,
        JsonElement schema,
        double temperature,
        int maxOutputTokens,
        CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(model)}:generateContent");
        request.Headers.Add("x-goog-api-key", key);
        request.Content = JsonContent.Create(new
        {
            systemInstruction = new
            {
                parts = new[] { new { text = systemPrompt } }
            },
            contents = new[] { new { role = "user", parts = new[] { new { text = userText } } } },
            generationConfig = BuildGenerationConfig(schema, temperature, maxOutputTokens)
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
        var usage = new AiProviderUsage(
            Model: root.TryGetProperty("modelVersion", out var mv) ? mv.GetString() : model,
            RequestId: root.TryGetProperty("responseId", out var rid) ? rid.GetString() : null,
            InputTokens: Token("promptTokenCount"),
            OutputTokens: Token("candidatesTokenCount"),
            ThinkingTokens: Token("thoughtsTokenCount"),
            CachedTokens: Token("cachedContentTokenCount"),
            HttpStatus: (int)response.StatusCode);
        try
        {
            if (!root.TryGetProperty("candidates", out var candidates) || candidates.ValueKind != JsonValueKind.Array || candidates.GetArrayLength() == 0)
                throw new DokkaiProviderException("Provider returned no candidate.", false);
            var candidate = candidates[0];
            var finish = candidate.TryGetProperty("finishReason", out var f) ? f.GetString() : null;
            if (finish != "STOP")
                throw new DokkaiProviderException($"Provider response did not finish: {finish ?? "missing finishReason"}.", finish == "MAX_TOKENS");
            var text = string.Concat(candidate.GetProperty("content").GetProperty("parts").EnumerateArray().Where(x => x.TryGetProperty("text", out _)).Select(x => x.GetProperty("text").GetString()));
            var payload = JsonSerializer.Deserialize<T>(text, WebJson) ?? throw new JsonException();
            return (payload, Token("promptTokenCount"), Token("candidatesTokenCount"), Token("thoughtsTokenCount"), usage);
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

    public async Task<LlmDokkaiResult> Generate(string model, LlmDokkaiRequest input, CancellationToken ct)
    {
        var (resolvedModel, key) = ResolveCredentials(model, input.Kind);
        var prompt = DokkaiPrompt.Build(input.Level, input.Kind, input.Length);
        if (!string.IsNullOrWhiteSpace(input.ValidationFeedback))
            prompt += "\nCORRECTION REQUIRED: " + input.ValidationFeedback;
        var temperature = string.IsNullOrWhiteSpace(input.ValidationFeedback) ? 0.4 : 0.25;
        var (content, inputTokens, outputTokens, thinkingTokens, usage) = await InvokeGemini<DokkaiContent>(
            resolvedModel,
            key,
            prompt,
            DokkaiPrompt.FormatUserRequest(input),
            BuildFullSchema(input.Kind, input.Questions),
            temperature,
            12000,
            ct);
        return new(content, inputTokens, outputTokens, thinkingTokens, usage);
    }

    public async Task<LlmPassageResult> GeneratePassages(string model, LlmDokkaiRequest input, CancellationToken ct)
    {
        var (resolvedModel, key) = ResolveCredentials(model, input.Kind);
        var prompt = DokkaiPrompt.BuildPassagesPrompt(input.Level, input.Kind, input.Length);
        if (!string.IsNullOrWhiteSpace(input.ValidationFeedback))
            prompt += "\nCORRECTION REQUIRED: " + input.ValidationFeedback;
        var (draft, inputTokens, outputTokens, thinkingTokens, usage) = await InvokeGemini<DokkaiPassageDraft>(
            resolvedModel,
            key,
            prompt,
            DokkaiPrompt.FormatUserRequest(input),
            BuildPassagesSchema(input.Kind),
            0.45,
            6000,
            ct);
        return new(draft, inputTokens, outputTokens, thinkingTokens, usage);
    }

    public async Task<LlmPassageResult> RepairPassages(string model, LlmPassageRepairRequest input, CancellationToken ct)
    {
        var (resolvedModel, key) = ResolveCredentials(model, input.Kind);
        var prompt = DokkaiPrompt.BuildPassageRepairPrompt(input.Level, input.Kind, input.TargetLength, input.ValidationFeedback);
        var (draft, inputTokens, outputTokens, thinkingTokens, usage) = await InvokeGemini<DokkaiPassageDraft>(
            resolvedModel,
            key,
            prompt,
            DokkaiPrompt.FormatDraftForRepair(input),
            BuildPassagesSchema(input.Kind),
            0.25,
            6000,
            ct);
        return new(draft, inputTokens, outputTokens, thinkingTokens, usage);
    }

    public async Task<LlmQuestionsResult> GenerateQuestions(string model, LlmQuestionsRequest input, CancellationToken ct)
    {
        var (resolvedModel, key) = ResolveCredentials(model, input.Kind);
        var prompt = DokkaiPrompt.BuildQuestionsPrompt(input.Level, input.Kind, input.Questions, input.ValidationFeedback);
        var (draft, inputTokens, outputTokens, thinkingTokens, usage) = await InvokeGemini<DokkaiQuestionsDraft>(
            resolvedModel,
            key,
            prompt,
            DokkaiPrompt.FormatPassagesForQuestions(input),
            BuildQuestionsSchema(input.Questions),
            0.25,
            8000,
            ct);
        return new(draft.Questions, inputTokens, outputTokens, thinkingTokens, usage);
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
