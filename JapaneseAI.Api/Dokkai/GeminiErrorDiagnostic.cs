using System.Text.Json;

namespace JapaneseAI.Api.Dokkai;
// Only fixed diagnostic text is persisted. Never expose provider bodies, keys or prompts.
internal static class GeminiErrorDiagnostic
{
    public static async Task<string> Describe(HttpContent content, int code, CancellationToken ct)
    {
        var prefix = $"Gemini HTTP {code}";
        try
        {
            await using var stream = await content.ReadAsStreamAsync(ct);
            var buffer = new byte[16384];
            var length = 0;
            while (length < buffer.Length)
            {
                var read = await stream.ReadAsync(buffer.AsMemory(length), ct);
                if (read == 0)
                    break;
                length += read;
            }

            using var json = JsonDocument.Parse(buffer.AsMemory(0, length));
            var root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("error", out var error) || error.ValueKind != JsonValueKind.Object)
                return prefix;
            static string Field(JsonElement item, string name) =>
                item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : "";
            var status = Field(error, "status").ToUpperInvariant();
            if (status is "INVALID_ARGUMENT" or "FAILED_PRECONDITION" or "PERMISSION_DENIED" or "UNAUTHENTICATED" or "RESOURCE_EXHAUSTED" or "NOT_FOUND" or "UNAVAILABLE" or "INTERNAL" or "DEADLINE_EXCEEDED")
                prefix += $" [{status}]";
            var message = Field(error, "message");
            bool Has(string text) => message.Contains(text, StringComparison.OrdinalIgnoreCase);
            if (Has("free tier") && (Has("country") || Has("region") || Has("location")))
                return prefix + ": Free-tier availability restriction for the request location; check Google project eligibility and billing requirements.";
            if (Has("location is not supported") || Has("location not supported") || Has("region is not supported") || Has("country is not supported") || Has("unsupported location") || Has("unsupported region") || Has("not available in your country"))
                return prefix + ": Request location is not supported by the provider; verify the backend outbound region against Google's supported regions.";
            if (Has("api key") && (Has("invalid") || Has("expired") || Has("not valid")))
                return prefix + ": API key is invalid or expired; check the server secret.";
            if (Has("billing"))
                return prefix + ": Google project billing prerequisite is not satisfied; check the project in AI Studio.";
            if (Has("schema") || Has("responseSchema") || Has("response_schema"))
                return prefix + ": Structured-output schema was rejected; check model support and schema constraints.";
            if (status == "INVALID_ARGUMENT")
                return prefix + ": Invalid request parameters; check the selected model and generation configuration.";
            if (status == "PERMISSION_DENIED")
                return prefix + ": Project or API key permission denied; check API restrictions and model access.";
            if (status == "RESOURCE_EXHAUSTED")
                return prefix + ": Provider quota or rate limit exceeded.";
            if (status == "FAILED_PRECONDITION")
                return prefix + ": Google project prerequisites are not satisfied; check provider eligibility and billing.";
            return prefix;
        }
        catch (Exception error) when (error is JsonException or IOException or HttpRequestException)
        {
            return prefix;
        }
    }
}
