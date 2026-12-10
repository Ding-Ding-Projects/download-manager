using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;

namespace DownloadManager.Core.Downloads;

internal static class DownloadRetryPolicy
{
    public const int MaximumAttempts = 4;
    private static readonly TimeSpan MaximumDelay = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan BaseDelay = TimeSpan.FromSeconds(1);

    public static bool TryGetDelay(Exception exception, int failedAttempt, CancellationToken token,
        out TimeSpan delay)
    {
        delay = default;
        if (token.IsCancellationRequested) return false;

        TimeSpan? retryAfter = null;
        switch (exception)
        {
            case TransientDownloadException transient:
                retryAfter = transient.RetryAfter;
                break;
            case HttpRequestException { StatusCode: null }:
                break;
            case HttpRequestException { StatusCode: { } status } when IsTransientStatus(status):
                break;
            case TaskCanceledException:
                // HttpClient timeouts are canceled tasks without cancellation of this download.
                break;
            default:
                return false;
        }

        var seconds = Math.Min(MaximumDelay.TotalSeconds,
            BaseDelay.TotalSeconds * Math.Pow(2, Math.Clamp(failedAttempt - 1, 0, 10)));
        delay = retryAfter is { } serverDelay && serverDelay > TimeSpan.Zero && serverDelay <= MaximumDelay
            ? serverDelay
            : TimeSpan.FromSeconds(seconds);
        return true;
    }

    public static void ThrowIfTransientResponse(HttpResponseMessage response)
    {
        if (!IsTransientStatus(response.StatusCode)) return;
        throw new TransientDownloadException(ReadRetryAfter(response.Headers), response.StatusCode);
    }

    public static bool IsNetworkReadFailure(Exception exception, CancellationToken token) =>
        !token.IsCancellationRequested && exception is (IOException or HttpRequestException or SocketException);

    public static bool IsTransientStatus(HttpStatusCode status) => status is
        HttpStatusCode.RequestTimeout or (HttpStatusCode)429 or
        HttpStatusCode.InternalServerError or HttpStatusCode.BadGateway or
        HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout;

    public static string GetSafeErrorMessage(Exception exception) => exception switch
    {
        TransientDownloadException => "The temporary network issue persisted after the retry limit. The partial download was preserved.",
        HttpRequestException { StatusCode: { } status } when IsTransientStatus(status) =>
            "The temporary network issue persisted after the retry limit. The partial download was preserved.",
        HttpRequestException { StatusCode: { } status } => $"The server returned HTTP {(int)status} ({status}).",
        HttpRequestException => "The network request failed. The partial download was preserved.",
        TaskCanceledException => "The network request timed out. The partial download was preserved.",
        IOException => "The transfer could not read or write its partial data.",
        _ => exception.Message
    };

    private static TimeSpan? ReadRetryAfter(HttpResponseHeaders headers)
    {
        try
        {
            var retryAfter = headers.RetryAfter;
            if (retryAfter?.Delta is { } delta) return delta;
            if (retryAfter?.Date is { } date) return date - DateTimeOffset.UtcNow;
            return null;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}

internal sealed class TransientDownloadException(TimeSpan? retryAfter, HttpStatusCode? status = null)
    : IOException("The download encountered a temporary network response.")
{
    public TimeSpan? RetryAfter { get; } = retryAfter;
    public HttpStatusCode? Status { get; } = status;

    /// <summary>The host is limiting this connection rather than failing, so a new internet address may help.</summary>
    public bool IsHostLimit => Status == (HttpStatusCode)429 || RetryAfter is { } wait && wait > TimeSpan.FromSeconds(30);
}
