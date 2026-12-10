using System.Net;
using System.Net.Sockets;
using System.Text;

namespace DownloadManager.Core.ClickNLoad;

/// <summary>
/// A small HTTP listener on 127.0.0.1:9666 that answers Click'n'Load pages like JDownloader does.
/// It only binds the loopback address, reads at most 1 MB per request, and hands every batch to the
/// LinkGrabber for review instead of starting downloads.
/// </summary>
public sealed class ClickNLoadServer : IDisposable
{
    public const int Port = 9666;
    private const int MaxRequestBytes = 1024 * 1024;
    private readonly Func<ClickNLoadBatch, Task> _received;
    private readonly Action<string>? _problem;
    private TcpListener? _listener;
    private CancellationTokenSource? _stop;

    public ClickNLoadServer(Func<ClickNLoadBatch, Task> received, Action<string>? problem = null)
    {
        _received = received;
        _problem = problem;
    }

    public bool IsRunning => _listener is not null;

    /// <summary>Starts listening. Returns false with a reason when the port is taken, for example by JDownloader itself.</summary>
    public bool Start(out string? reason)
    {
        reason = null;
        if (_listener is not null) return true;
        try
        {
            var listener = new TcpListener(IPAddress.Loopback, Port);
            listener.Start();
            _listener = listener;
            _stop = new CancellationTokenSource();
            _ = AcceptLoopAsync(listener, _stop.Token);
            return true;
        }
        catch (SocketException exception)
        {
            reason = exception.SocketErrorCode == SocketError.AddressAlreadyInUse
                ? $"Port {Port} is already in use, probably by JDownloader. Close it to receive Click'n'Load links here."
                : exception.Message;
            return false;
        }
    }

    public void Stop()
    {
        _stop?.Cancel();
        _listener?.Stop();
        _listener = null;
    }

    public void Dispose() => Stop();

    private async Task AcceptLoopAsync(TcpListener listener, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await listener.AcceptTcpClientAsync(token).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is OperationCanceledException or ObjectDisposedException or SocketException)
            {
                return;
            }
            _ = HandleAsync(client, token);
        }
    }

    private async Task HandleAsync(TcpClient client, CancellationToken token)
    {
        using var _ = client;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            var stream = client.GetStream();
            var request = await ReadRequestAsync(stream, timeout.Token).ConfigureAwait(false);
            if (request is null) return;
            var (status, type, body) = await RespondAsync(request.Value.Method, request.Value.Path, request.Value.Body).ConfigureAwait(false);
            var bytes = Encoding.UTF8.GetBytes(body);
            var head = $"HTTP/1.1 {status}\r\nContent-Type: {type}\r\nContent-Length: {bytes.Length}\r\nAccess-Control-Allow-Origin: *\r\nConnection: close\r\n\r\n";
            await stream.WriteAsync(Encoding.ASCII.GetBytes(head), timeout.Token).ConfigureAwait(false);
            await stream.WriteAsync(bytes, timeout.Token).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or OperationCanceledException or SocketException)
        {
        }
    }

    private async Task<(string Status, string Type, string Body)> RespondAsync(string method, string path, string body)
    {
        var route = path.Split('?')[0].TrimEnd('/').ToLowerInvariant();
        switch (route)
        {
            case "" or "/flash":
                return ("200 OK", "text/plain", "JDownloader\r\n");
            case "/jdcheck.js":
                return ("200 OK", "text/javascript", "jdownloader=true;\r\nvar version='18507';\r\n");
            case "/crossdomain.xml":
                return ("200 OK", "text/xml", "<?xml version=\"1.0\"?>\r\n<!DOCTYPE cross-domain-policy SYSTEM \"http://www.macromedia.com/xml/dtds/cross-domain-policy.dtd\">\r\n<cross-domain-policy><allow-access-from domain=\"*\" /></cross-domain-policy>\r\n");
            case "/flash/add" or "/flash/addcrypted2" when method == "POST":
                var form = ParseForm(body);
                try
                {
                    var batch = route == "/flash/add" ? ClickNLoadDecoder.FromPlain(form) : ClickNLoadDecoder.FromCrypted(form);
                    if (batch.Links.Count == 0) return ("200 OK", "text/plain", "failed\r\n");
                    await _received(batch).ConfigureAwait(false);
                    return ("200 OK", "text/plain", "success\r\n");
                }
                catch (Exception exception) when (exception is FormatException or System.Security.Cryptography.CryptographicException)
                {
                    _problem?.Invoke("A Click'n'Load page sent links that could not be read: " + exception.Message);
                    return ("200 OK", "text/plain", "failed\r\n");
                }
            default:
                return ("404 Not Found", "text/plain", "not found\r\n");
        }
    }

    private static async Task<(string Method, string Path, string Body)?> ReadRequestAsync(NetworkStream stream, CancellationToken token)
    {
        var buffer = new List<byte>();
        var chunk = new byte[8192];
        int headerEnd = -1;
        while (headerEnd < 0)
        {
            var read = await stream.ReadAsync(chunk, token).ConfigureAwait(false);
            if (read == 0) return null;
            buffer.AddRange(chunk.AsSpan(0, read).ToArray());
            if (buffer.Count > MaxRequestBytes) return null;
            headerEnd = IndexOf(buffer, "\r\n\r\n"u8.ToArray());
        }
        var header = Encoding.ASCII.GetString(buffer.GetRange(0, headerEnd).ToArray());
        var lines = header.Split("\r\n");
        var first = lines[0].Split(' ');
        if (first.Length < 2) return null;
        var length = 0;
        foreach (var line in lines.Skip(1))
            if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase) && int.TryParse(line[15..].Trim(), out var value)) length = value;
        if (length < 0 || length > MaxRequestBytes) return null;
        var bodyStart = headerEnd + 4;
        while (buffer.Count - bodyStart < length)
        {
            var read = await stream.ReadAsync(chunk, token).ConfigureAwait(false);
            if (read == 0) break;
            buffer.AddRange(chunk.AsSpan(0, read).ToArray());
        }
        var body = Encoding.UTF8.GetString(buffer.GetRange(bodyStart, Math.Min(length, buffer.Count - bodyStart)).ToArray());
        return (first[0].ToUpperInvariant(), first[1], body);
    }

    private static int IndexOf(List<byte> data, byte[] pattern)
    {
        for (var index = 0; index <= data.Count - pattern.Length; index++)
        {
            var match = true;
            for (var offset = 0; offset < pattern.Length && match; offset++) match = data[index + offset] == pattern[offset];
            if (match) return index;
        }
        return -1;
    }

    private static Dictionary<string, string> ParseForm(string body)
    {
        var form = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in body.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var equals = pair.IndexOf('=');
            var key = WebUtility.UrlDecode(equals < 0 ? pair : pair[..equals]);
            var value = equals < 0 ? string.Empty : WebUtility.UrlDecode(pair[(equals + 1)..]);
            form[key] = value;
        }
        return form;
    }
}
