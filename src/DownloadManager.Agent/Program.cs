// Download agent for Download Manager download machines.
//
// The agent downloads files from its own network connection (optionally through NordVPN on Linux)
// and serves the finished file back to the Download Manager app, which copies it to the folder the
// user chose. Configuration comes from environment variables:
//   AGENT_TOKEN        required access token; every request must send "Authorization: Bearer <token>"
//   AGENT_URLS         listen addresses, default http://0.0.0.0:8765
//   AGENT_DATA         working folder for downloads, default ./agent-data
//   AGENT_NAME         display name, default the machine name
//   AGENT_KEEP_HOURS   hours a finished file is kept before cleanup, default 24
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls(Environment.GetEnvironmentVariable("AGENT_URLS") ?? "http://0.0.0.0:8765");
// Runs as a Windows service or systemd service when started by one; otherwise as a console program.
builder.Host.UseWindowsService().UseSystemd();
var app = builder.Build();

var token = Environment.GetEnvironmentVariable("AGENT_TOKEN");
if (string.IsNullOrWhiteSpace(token) || token.Length < 16)
{
    Console.Error.WriteLine("Set AGENT_TOKEN to an access token of at least 16 characters before starting the agent.");
    return 1;
}
var dataRoot = Path.GetFullPath(Environment.GetEnvironmentVariable("AGENT_DATA") ?? "agent-data");
Directory.CreateDirectory(dataRoot);
var agentName = Environment.GetEnvironmentVariable("AGENT_NAME") ?? Environment.MachineName;
var keepHours = int.TryParse(Environment.GetEnvironmentVariable("AGENT_KEEP_HOURS"), out var hours) && hours > 0 ? hours : 24;
var jobs = new ConcurrentDictionary<string, Job>();
var vpn = new NordVpn();
var http = new HttpClient(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) }) { Timeout = Timeout.InfiniteTimeSpan };
var tokenBytes = Encoding.UTF8.GetBytes(token);

app.Use(async (context, next) =>
{
    var header = context.Request.Headers.Authorization.ToString();
    byte[] supplied = header.StartsWith("Bearer ", StringComparison.Ordinal) ? Encoding.UTF8.GetBytes(header[7..]) : [];
    if (!CryptographicOperations.FixedTimeEquals(supplied, tokenBytes))
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return;
    }
    await next();
});

app.MapGet("/api/status", async () =>
{
    var free = new DriveInfo(Path.GetPathRoot(dataRoot)!).AvailableFreeSpace;
    var status = await vpn.StatusAsync();
    return Results.Json(new
    {
        name = agentName,
        operatingSystem = RuntimeInformation.OSDescription,
        freeBytes = free,
        activeJobs = jobs.Values.Count(job => job.State is "queued" or "connecting" or "downloading"),
        nordVpnInstalled = status.Installed,
        nordVpnConnected = status.Connected,
        nordVpnCountry = status.Country,
        agentVersion = typeof(Job).Assembly.GetName().Version?.ToString() ?? "1.0"
    });
});

app.MapPost("/api/jobs", (JobRequest request) =>
{
    if (!Uri.TryCreate(request.Url, UriKind.Absolute, out var source) || source.Scheme is not ("http" or "https"))
        return Results.BadRequest("The address must be an HTTP or HTTPS URL.");
    var fileName = SafeName(request.FileName);
    // The same address and file name reuse one job, so the app can resume after a restart.
    var id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source.AbsoluteUri + "\n" + fileName)))[..24].ToLowerInvariant();
    var job = jobs.GetOrAdd(id, _ => new Job(id, source, fileName, request.Referrer, request.NordVpnCountry, Path.Combine(dataRoot, id)));
    if (job.State is "failed" or "canceled") job.Reset();
    if (job.State == "queued") job.Start(() => RunAsync(job));
    return Results.Json(job.Snapshot());
});

app.MapGet("/api/jobs/{id}", (string id) =>
    jobs.TryGetValue(id, out var job) ? Results.Json(job.Snapshot()) : Results.NotFound());

app.MapGet("/api/jobs/{id}/file", (string id) =>
{
    if (!jobs.TryGetValue(id, out var job) || job.State != "completed" || !File.Exists(job.FilePath)) return Results.NotFound();
    return Results.File(job.FilePath, "application/octet-stream", job.FileName, enableRangeProcessing: true);
});

app.MapDelete("/api/jobs/{id}", (string id) =>
{
    if (!jobs.TryRemove(id, out var job)) return Results.NotFound();
    job.Cancel();
    try { if (Directory.Exists(job.Folder)) Directory.Delete(job.Folder, recursive: true); } catch (IOException) { }
    return Results.NoContent();
});

_ = Task.Run(async () =>
{
    while (true)
    {
        await Task.Delay(TimeSpan.FromMinutes(10));
        foreach (var job in jobs.Values.Where(job => job.FinishedAt is { } done && DateTimeOffset.UtcNow - done > TimeSpan.FromHours(keepHours)).ToArray())
        {
            jobs.TryRemove(job.Id, out _);
            try { if (Directory.Exists(job.Folder)) Directory.Delete(job.Folder, recursive: true); } catch (IOException) { }
        }
    }
});

Console.WriteLine($"Download agent \"{agentName}\" is storing files in {dataRoot}.");
await app.RunAsync();
return 0;

async Task RunAsync(Job job)
{
    try
    {
        job.State = "connecting";
        if (!string.IsNullOrWhiteSpace(job.VpnCountry)) await vpn.EnsureConnectedAsync(job.VpnCountry!, job.Token);
        Directory.CreateDirectory(job.Folder);
        var partial = job.FilePath + ".part";
        var existing = File.Exists(partial) ? new FileInfo(partial).Length : 0;
        using var request = new HttpRequestMessage(HttpMethod.Get, job.Source);
        if (job.Referrer is { Length: > 0 } referrer && Uri.TryCreate(referrer, UriKind.Absolute, out var referrerUri)) request.Headers.Referrer = referrerUri;
        if (existing > 0) request.Headers.Range = new RangeHeaderValue(existing, null);
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, job.Token);
        response.EnsureSuccessStatusCode();
        if (existing > 0 && response.StatusCode != System.Net.HttpStatusCode.PartialContent) existing = 0;
        job.Total = response.Content.Headers.ContentRange?.Length ?? (response.Content.Headers.ContentLength is { } length ? (long?)(existing + length) : null);
        job.Received = existing;
        job.State = "downloading";
        await using var input = await response.Content.ReadAsStreamAsync(job.Token);
        await using (var output = new FileStream(partial, existing > 0 ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.Read, 128 * 1024, true))
        {
            var buffer = new byte[128 * 1024];
            var clock = Stopwatch.StartNew();
            var window = 0L;
            int read;
            while ((read = await input.ReadAsync(buffer, job.Token)) > 0)
            {
                await output.WriteAsync(buffer.AsMemory(0, read), job.Token);
                job.Received += read;
                window += read;
                if (clock.Elapsed >= TimeSpan.FromMilliseconds(500))
                {
                    job.Rate = window / clock.Elapsed.TotalSeconds;
                    window = 0;
                    clock.Restart();
                }
            }
        }
        if (job.Total is { } total && job.Received != total) throw new IOException("The source closed the connection before the whole file arrived.");
        File.Move(partial, job.FilePath, overwrite: true);
        job.Total ??= job.Received;
        job.Rate = 0;
        job.State = "completed";
    }
    catch (OperationCanceledException)
    {
        job.State = "canceled";
    }
    catch (Exception exception)
    {
        job.Error = exception.Message;
        job.State = "failed";
    }
    finally
    {
        job.FinishedAt = DateTimeOffset.UtcNow;
    }
}

static string SafeName(string? name)
{
    var value = Path.GetFileName(name ?? string.Empty);
    foreach (var invalid in Path.GetInvalidFileNameChars().Concat(['/', '\\', ':'])) value = value.Replace(invalid, '_');
    return string.IsNullOrWhiteSpace(value) || value is "." or ".." ? "download" : value;
}

record JobRequest(string Url, string? FileName, string? Referrer, string? NordVpnCountry);

sealed class Job(string id, Uri source, string fileName, string? referrer, string? vpnCountry, string folder)
{
    private CancellationTokenSource _cancel = new();
    public string Id { get; } = id;
    public Uri Source { get; } = source;
    public string FileName { get; } = fileName;
    public string? Referrer { get; } = referrer;
    public string? VpnCountry { get; } = vpnCountry;
    public string Folder { get; } = folder;
    public string FilePath => Path.Combine(Folder, FileName);
    public CancellationToken Token => _cancel.Token;
    public volatile string State = "queued";
    public long Received;
    public long? Total;
    public double Rate;
    public string? Error;
    public DateTimeOffset? FinishedAt;
    private int _started;

    public void Start(Func<Task> run)
    {
        if (Interlocked.Exchange(ref _started, 1) == 0) _ = Task.Run(run);
    }

    public void Reset()
    {
        _cancel = new CancellationTokenSource();
        Error = null;
        FinishedAt = null;
        State = "queued";
        Interlocked.Exchange(ref _started, 0);
    }

    public void Cancel() => _cancel.Cancel();

    public object Snapshot() => new
    {
        id = Id,
        state = State,
        receivedBytes = Interlocked.Read(ref Received),
        totalBytes = Total,
        bytesPerSecond = Rate,
        error = Error,
        nordVpnCountry = VpnCountry
    };
}

/// <summary>Drives the NordVPN command-line client on Linux, one connection change at a time.</summary>
sealed class NordVpn
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly bool _available = OperatingSystem.IsLinux() &&
        Environment.GetEnvironmentVariable("PATH")?.Split(':').Any(dir => File.Exists(Path.Combine(dir, "nordvpn"))) == true;

    public async Task<(bool Installed, bool Connected, string? Country)> StatusAsync()
    {
        if (!_available) return (false, false, null);
        var output = await RunAsync("status", CancellationToken.None);
        var connected = output.Contains("Status: Connected", StringComparison.OrdinalIgnoreCase);
        var country = output.Split('\n').Select(line => line.Trim())
            .FirstOrDefault(line => line.StartsWith("Country:", StringComparison.OrdinalIgnoreCase))?[8..].Trim();
        return (true, connected, connected ? country : null);
    }

    public async Task EnsureConnectedAsync(string country, CancellationToken token)
    {
        if (!_available) throw new InvalidOperationException("NordVPN is not installed on this download machine.");
        await _gate.WaitAsync(token);
        try
        {
            var status = await StatusAsync();
            if (status.Connected && string.Equals(status.Country?.Replace(' ', '_'), country.Replace(' ', '_'), StringComparison.OrdinalIgnoreCase)) return;
            var output = await RunAsync($"connect {country.Replace(' ', '_')}", token);
            if (!(await StatusAsync()).Connected) throw new InvalidOperationException($"NordVPN could not connect to {country}: {output.Trim()}");
        }
        finally { _gate.Release(); }
    }

    private static async Task<string> RunAsync(string arguments, CancellationToken token)
    {
        using var process = Process.Start(new ProcessStartInfo("nordvpn", arguments)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        }) ?? throw new InvalidOperationException("NordVPN could not be started.");
        var output = await process.StandardOutput.ReadToEndAsync(token) + await process.StandardError.ReadToEndAsync(token);
        await process.WaitForExitAsync(token);
        return output;
    }
}
