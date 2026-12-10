using System.Diagnostics;

namespace DownloadManager.Core.Reconnect;

/// <summary>How a reconnect asks for a new internet address.</summary>
public enum ReconnectMethod
{
    /// <summary>Runs a program or script, such as a router's command-line tool.</summary>
    RunProgram,
    /// <summary>Sends one HTTP request, such as a router's reconnect page.</summary>
    HttpRequest
}

/// <summary>Reconnect settings, after JDownloader's reconnect feature.</summary>
public sealed record ReconnectSettings
{
    public bool Enabled { get; init; }
    /// <summary>Reconnect on its own when a host makes downloads wait (HTTP 429, or Retry-After over 30 seconds).</summary>
    public bool Automatic { get; init; } = true;
    public ReconnectMethod Method { get; init; } = ReconnectMethod.RunProgram;
    public string Program { get; init; } = string.Empty;
    public string Arguments { get; init; } = string.Empty;
    public string Url { get; init; } = string.Empty;
    public string HttpMethod { get; init; } = "POST";
    /// <summary>How long to wait for the connection to come back, in seconds.</summary>
    public int WaitSeconds { get; init; } = 60;
    /// <summary>At most this many reconnects in any hour.</summary>
    public int MaxPerHour { get; init; } = 4;

    [System.Text.Json.Serialization.JsonIgnore]
    public string? Problem => !Enabled ? null : Method switch
    {
        ReconnectMethod.RunProgram when string.IsNullOrWhiteSpace(Program) => "Choose the program or script to run.",
        ReconnectMethod.HttpRequest when !Uri.TryCreate(Url, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") =>
            "Enter the full address of the reconnect page, starting with http:// or https://.",
        _ => null
    };
}

/// <summary>The outcome of one reconnect.</summary>
public sealed record ReconnectResult(bool Succeeded, string Message, DateTimeOffset At);

/// <summary>Runs reconnects one at a time, no more often than the settings allow, and waits for the connection to return.</summary>
public sealed class Reconnector
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Queue<DateTimeOffset> _recent = new();
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(20) };

    public ReconnectSettings Settings { get; set; } = new();

    /// <summary>Raised before and after every reconnect, for status lines and notifications.</summary>
    public event Action<string>? StatusChanged;

    public ReconnectResult? Last { get; private set; }

    public bool IsRunning => _gate.CurrentCount == 0;

    /// <summary>Reconnects now. A reconnect already running is joined instead of starting a second one.</summary>
    public async Task<ReconnectResult> ReconnectAsync(string reason, CancellationToken token)
    {
        var settings = Settings;
        if (!settings.Enabled) return Done(false, "Reconnect is off in Settings.");
        if (settings.Problem is { } problem) return Done(false, problem);

        var joined = !await _gate.WaitAsync(0, token).ConfigureAwait(false);
        if (joined)
        {
            await _gate.WaitAsync(token).ConfigureAwait(false);
            _gate.Release();
            return Last ?? Done(false, "The other reconnect did not report a result.");
        }
        try
        {
            var now = DateTimeOffset.Now;
            while (_recent.Count > 0 && now - _recent.Peek() > TimeSpan.FromHours(1)) _recent.Dequeue();
            if (_recent.Count >= Math.Max(1, settings.MaxPerHour))
                return Done(false, $"Skipped: already reconnected {_recent.Count} times in the last hour.");
            _recent.Enqueue(now);

            StatusChanged?.Invoke($"Reconnecting: {reason}");
            if (settings.Method == ReconnectMethod.RunProgram) await RunProgramAsync(settings, token).ConfigureAwait(false);
            else await SendRequestAsync(settings, token).ConfigureAwait(false);

            var back = await WaitForConnectionAsync(TimeSpan.FromSeconds(Math.Clamp(settings.WaitSeconds, 5, 600)), token).ConfigureAwait(false);
            return Done(back, back ? "Reconnected. Waiting downloads retry now." : "The connection did not come back in time.");
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.ComponentModel.Win32Exception or HttpRequestException or TaskCanceledException or IOException)
        {
            return Done(false, "Reconnect failed: " + exception.Message);
        }
        finally
        {
            _gate.Release();
        }
    }

    private ReconnectResult Done(bool succeeded, string message)
    {
        Last = new ReconnectResult(succeeded, message, DateTimeOffset.Now);
        StatusChanged?.Invoke(message);
        return Last;
    }

    private static async Task RunProgramAsync(ReconnectSettings settings, CancellationToken token)
    {
        using var process = Process.Start(new ProcessStartInfo(settings.Program.Trim(), settings.Arguments)
        {
            UseShellExecute = false,
            CreateNoWindow = true
        }) ?? throw new InvalidOperationException("The program did not start.");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromMinutes(2));
        try
        {
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            throw new InvalidOperationException("The program ran for more than two minutes and was stopped.");
        }
        if (process.ExitCode != 0) throw new InvalidOperationException($"The program ended with code {process.ExitCode}.");
    }

    private static async Task SendRequestAsync(ReconnectSettings settings, CancellationToken token)
    {
        using var request = new HttpRequestMessage(new HttpMethod(string.IsNullOrWhiteSpace(settings.HttpMethod) ? "POST" : settings.HttpMethod.Trim().ToUpperInvariant()), settings.Url.Trim());
        Accounts.HostAccounts.Apply(request);
        try
        {
            using var response = await Client.SendAsync(request, token).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException && !token.IsCancellationRequested)
        {
            // A router often drops the connection while it reconnects, so a lost answer is expected.
        }
    }

    /// <summary>Waits a moment for the line to drop, then polls until a well-known address answers.</summary>
    private static async Task<bool> WaitForConnectionAsync(TimeSpan limit, CancellationToken token)
    {
        await Task.Delay(TimeSpan.FromSeconds(3), token).ConfigureAwait(false);
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed < limit)
        {
            try
            {
                using var probe = new HttpRequestMessage(System.Net.Http.HttpMethod.Head, "https://www.msftconnecttest.com/connecttest.txt");
                using var response = await Client.SendAsync(probe, token).ConfigureAwait(false);
                if (response.IsSuccessStatusCode) return true;
            }
            catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException && !token.IsCancellationRequested)
            {
            }
            await Task.Delay(TimeSpan.FromSeconds(2), token).ConfigureAwait(false);
        }
        return false;
    }
}
