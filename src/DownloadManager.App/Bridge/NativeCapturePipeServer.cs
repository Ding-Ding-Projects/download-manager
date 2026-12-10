using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace DownloadManager.App.Bridge;

internal sealed class NativeCapturePipeServer(Func<JsonElement, Task<string>> handler) : IDisposable
{
    private const string PipeName = "DownloadManager.Capture.v1";
    private const int MaximumMessageBytes = 64 * 1024;
    private readonly CancellationTokenSource _stop = new();
    private Task? _serverTask;

    public void Start() => _serverTask ??= Task.Run(AcceptLoopAsync);

    private async Task AcceptLoopAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            await using var pipe = new NamedPipeServerStream(
                PipeName,
                PipeDirection.InOut,
                1,
                PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            try
            {
                await pipe.WaitForConnectionAsync(_stop.Token);
                var requestLine = await ReadBoundedLineAsync(pipe, _stop.Token);
                using var document = JsonDocument.Parse(requestLine);
                var response = await handler(document.RootElement.Clone());
                await WriteResponseAsync(pipe, response, _stop.Token);
            }
            catch (OperationCanceledException) when (_stop.IsCancellationRequested)
            {
                break;
            }
            catch (JsonException)
            {
                await TryWriteErrorAsync(pipe, "The browser request was not valid JSON.");
            }
            catch (InvalidDataException)
            {
                await TryWriteErrorAsync(pipe, "The browser request exceeded the supported size.");
            }
            catch (IOException)
            {
                // The requesting native host may leave before a response is written.
            }
            catch (Exception)
            {
                await TryWriteErrorAsync(pipe, "The download manager could not process the browser request.");
            }
        }
    }

    private static async Task<string> ReadBoundedLineAsync(Stream stream, CancellationToken token)
    {
        var bytes = new List<byte>(1024);
        var single = new byte[1];
        while (bytes.Count < MaximumMessageBytes)
        {
            var read = await stream.ReadAsync(single, token);
            if (read == 0 || single[0] == (byte)'\n') break;
            if (single[0] != (byte)'\r') bytes.Add(single[0]);
        }
        if (bytes.Count == MaximumMessageBytes) throw new InvalidDataException("The browser request exceeded the supported size.");
        return Encoding.UTF8.GetString(bytes.ToArray());
    }

    private async Task TryWriteErrorAsync(Stream pipe, string message)
    {
        try
        {
            if (pipe is NamedPipeServerStream { IsConnected: true })
                await WriteResponseAsync(pipe, JsonSerializer.Serialize(new { id = (string?)null, status = "error", message }), _stop.Token);
        }
        catch
        {
            // A disconnect is reported by the native host as a failed handoff.
        }
    }

    private static async Task WriteResponseAsync(Stream pipe, string response, CancellationToken token)
    {
        var responseBytes = Encoding.UTF8.GetBytes(response + "\n");
        if (responseBytes.Length > MaximumMessageBytes) throw new InvalidDataException("The browser response exceeded the supported size.");
        await pipe.WriteAsync(responseBytes, token);
        await pipe.FlushAsync(token);
    }

    public void Dispose()
    {
        _stop.Cancel();
    }
}
