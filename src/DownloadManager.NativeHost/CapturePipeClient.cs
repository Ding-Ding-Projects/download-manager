using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace DownloadManager.NativeHost;

internal static class CapturePipeClient
{
    private const string PipeName = "DownloadManager.Capture.v1";
    private const int MaximumPipeMessageBytes = 64 * 1024;

    public static async Task<NativeMessage> SendAsync(NativeMessage request)
    {
        using var pipe = new NamedPipeClientStream(
            ".",
            PipeName,
            PipeDirection.InOut,
            PipeOptions.Asynchronous,
            System.Security.Principal.TokenImpersonationLevel.Identification);

        using var connectTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(4));
        try
        {
            await pipe.ConnectAsync(connectTimeout.Token);
        }
        catch (TimeoutException)
        {
            return NativeMessage.Error(request.Id, "Open the download manager before sending a browser download.");
        }
        catch (OperationCanceledException)
        {
            return NativeMessage.Error(request.Id, "Open the download manager before sending a browser download.");
        }

        var payload = JsonSerializer.Serialize(new
        {
            type = request.Type,
            id = request.Id,
            url = request.Url,
            fileName = request.FileName,
            contentType = request.ContentType,
            referrer = request.Referrer,
            expectedBytes = request.ExpectedBytes
        });
        if (Encoding.UTF8.GetByteCount(payload) > MaximumPipeMessageBytes)
            return NativeMessage.Error(request.Id, "The captured download details exceed the supported size.");

        using var reader = new StreamReader(pipe, new UTF8Encoding(false), false, 4096, leaveOpen: true);
        await using var writer = new StreamWriter(pipe, new UTF8Encoding(false), 4096, leaveOpen: true) { AutoFlush = true };
        await writer.WriteLineAsync(payload);

        var responseLine = await reader.ReadLineAsync();
        if (responseLine is null || Encoding.UTF8.GetByteCount(responseLine) > MaximumPipeMessageBytes)
            return NativeMessage.Error(request.Id, "The download manager returned an invalid response.");

        using var document = JsonDocument.Parse(responseLine);
        var root = document.RootElement;
        var responseId = root.TryGetProperty("id", out var idValue) ? idValue.GetString() : null;
        if (!string.Equals(responseId, request.Id, StringComparison.Ordinal))
            return NativeMessage.Error(request.Id, "The download manager response did not match this request.");
        if (request.Type == "status")
        {
            var connected = root.TryGetProperty("connected", out var connectedValue) && connectedValue.ValueKind == JsonValueKind.True;
            return NativeMessage.CreateStatus(request.Id, connected);
        }
        var status = root.TryGetProperty("status", out var statusValue) ? statusValue.GetString() : null;
        var message = root.TryGetProperty("message", out var messageValue) ? messageValue.GetString() : null;

        return status switch
        {
            "accepted" => NativeMessage.Accepted(request.Id),
            "canceled" => NativeMessage.Canceled(request.Id),
            "error" => NativeMessage.Error(request.Id, message ?? "The download manager could not accept this download."),
            _ => NativeMessage.Error(request.Id, "The download manager returned an unsupported response.")
        };
    }
}
