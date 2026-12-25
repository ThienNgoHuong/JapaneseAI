
using System.Net;
using JapaneseAI.BLL.Interfaces;
using JapaneseAI.BLL.Services;

namespace JapaneseAI.TranslationWorker.Services;

public static class GeminiRetryHelper
{
    public static async Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        Func<HttpRequestMessage> createRequest,
        int maxAttempts = 4,
        CancellationToken cancellationToken = default, IAiUsageService? usage = null, string feature = "Translation")
    {
        if (maxAttempts < 1)
            throw new ArgumentOutOfRangeException(nameof(maxAttempts));

        var requestId=Guid.NewGuid();
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                using var request = createRequest();

                var response = await AiHttpUsage.Send(client,request,usage,feature,requestId,attempt,cancellationToken);

                if (response.IsSuccessStatusCode)
                    return response;

                var retryable =
                    response.StatusCode == HttpStatusCode.TooManyRequests ||
                    response.StatusCode == HttpStatusCode.InternalServerError ||
                    response.StatusCode == HttpStatusCode.BadGateway ||
                    response.StatusCode == HttpStatusCode.ServiceUnavailable ||
                    response.StatusCode == HttpStatusCode.GatewayTimeout;

                if (!retryable || attempt == maxAttempts)
                    return response;

                var delay = GetDelay(response, attempt);

                Console.WriteLine(
                    $"Gemini HTTP {(int)response.StatusCode}. " +
                    $"Retry {attempt}/{maxAttempts - 1} " +
                    $"after {delay.TotalSeconds:0.0}s.");

                response.Dispose();

                await Task.Delay(delay, cancellationToken);
            }
            catch (HttpRequestException) when (
                attempt < maxAttempts &&
                !cancellationToken.IsCancellationRequested)
            {
                var delay = GetBackoff(attempt);

                Console.WriteLine(
                    $"Gemini network error. " +
                    $"Retry {attempt}/{maxAttempts - 1} " +
                    $"after {delay.TotalSeconds:0.0}s.");

                await Task.Delay(delay, cancellationToken);
            }
        }

        throw new InvalidOperationException(
            "Gemini retry loop ended unexpectedly.");
    }

    private static TimeSpan GetDelay(
        HttpResponseMessage response,
        int attempt)
    {
        var retryAfter = response.Headers.RetryAfter;

        if (retryAfter?.Delta is { } delta)
            return ClampDelay(delta);

        if (retryAfter?.Date is { } date)
            return ClampDelay(date - DateTimeOffset.UtcNow);

        return GetBackoff(attempt);
    }

    private static TimeSpan GetBackoff(int attempt)
    {
        // Exponential backoff + jitter.
        var seconds = Math.Min(30, Math.Pow(2, attempt));

        var jitter = Random.Shared.NextDouble();

        return TimeSpan.FromSeconds(seconds + jitter);
    }

    private static TimeSpan ClampDelay(TimeSpan delay)
    {
        if (delay < TimeSpan.Zero)
            return TimeSpan.Zero;

        return delay > TimeSpan.FromMinutes(2)
            ? TimeSpan.FromMinutes(2)
            : delay;
    }
}
