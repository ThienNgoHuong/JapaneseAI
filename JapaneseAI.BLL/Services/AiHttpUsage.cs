using System.Diagnostics;
using System.Text.Json;
using JapaneseAI.BLL.DTOs.AiUsage;
using JapaneseAI.BLL.Interfaces;

namespace JapaneseAI.BLL.Services;
/// <summary>Records transport attempts without claiming dictionary content has passed quality review.</summary>
public static class AiHttpUsage
{
    public static async Task<HttpResponseMessage> Send(
        HttpClient client,
        HttpRequestMessage request,
        IAiUsageService? recorder,
        string feature,
        Guid requestId,
        int attempt,
        CancellationToken ct)
    {
        if (recorder is null)
            return await client.SendAsync(request, ct);
        var at = DateTimeOffset.UtcNow;
        var watch = Stopwatch.StartNew();
        var status = "Failed";
        string? code = "NetworkError";
        AiProviderUsage? usage = null;
        var path = request.RequestUri?.AbsolutePath ?? "";
        var model = Uri.UnescapeDataString(path.Split('/').LastOrDefault()?.Split(':')[0] ?? "unknown");
        HttpResponseMessage? response = null;
        try
        {
            response = await client.SendAsync(request, ct);
            usage = new(Model: model, HttpStatus: (int)response.StatusCode);
            status = response.IsSuccessStatusCode ? "ResponseReceived" : "Failed";
            code = response.IsSuccessStatusCode ? null : "HttpError";
            if (response.IsSuccessStatusCode)
            {
                try
                {
                    using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
                    var root = doc.RootElement;
                    long? Token(string key) =>
                        root.TryGetProperty("usageMetadata", out var metadata) && metadata.TryGetProperty(key, out var n) && n.TryGetInt64(out var value) ? value : null;
                    usage = usage with
                    {
                        InputTokens = Token("promptTokenCount"),
                        OutputTokens = Token("candidatesTokenCount"),
                        ThinkingTokens = Token("thoughtsTokenCount"),
                        CachedTokens = Token("cachedContentTokenCount"),
                        RequestId = root.TryGetProperty("responseId", out var id) ? id.GetString() : null
                    };
                    if (!root.TryGetProperty("candidates", out var candidates) || candidates.ValueKind != JsonValueKind.Array || candidates.GetArrayLength() == 0 || !candidates[0].TryGetProperty("finishReason", out var finish) || finish.GetString() != "STOP")
                    {
                        status = "Failed";
                        code = "IncompleteResponse";
                    }
                }
                catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException)
                {
                    status = "Failed";
                    code = "InvalidResponse";
                }
            }

            return response;
        }
        catch (OperationCanceledException)
        {
            status = ct.IsCancellationRequested ? "Cancelled" : "TimedOut";
            code = status;
            response?.Dispose();
            throw;
        }
        catch
        {
            response?.Dispose();
            throw;
        }
        finally
        {
            await recorder.Record(new(requestId, null, null, attempt, feature, model, status, code, at, watch.ElapsedMilliseconds, usage));
        }
    }
}
