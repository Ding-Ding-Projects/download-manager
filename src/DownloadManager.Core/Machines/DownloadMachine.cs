using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DownloadManager.Core.Machines;

public enum MachineKind
{
    DockerImage,
    Ubuntu,
    Debian,
    Windows11,
    WindowsServerCore,
    WindowsServerDesktop
}

/// <summary>
/// A computer that runs the download agent. The agent fetches the file from its own network
/// connection; the manager then copies the finished file back to the destination the user chose.
/// </summary>
public sealed record DownloadMachine
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public string Name { get; init; } = "Download machine";
    public MachineKind Kind { get; init; } = MachineKind.DockerImage;
    public string Address { get; init; } = "http://localhost:8765";
    public string AccessToken { get; init; } = string.Empty;
    public bool UseNordVpn { get; init; }
    public string NordVpnCountry { get; init; } = string.Empty;

    [JsonIgnore]
    public bool SupportsNordVpn => Kind is MachineKind.DockerImage or MachineKind.Ubuntu or MachineKind.Debian;

    [JsonIgnore]
    public string KindLabel => Kind switch
    {
        MachineKind.DockerImage => "Docker image",
        MachineKind.Ubuntu => "Ubuntu",
        MachineKind.Debian => "Debian",
        MachineKind.Windows11 => "Windows 11",
        MachineKind.WindowsServerCore => "Windows Server Core",
        MachineKind.WindowsServerDesktop => "Windows Server with Desktop Experience",
        _ => Kind.ToString()
    };
}

public sealed record MachineStatus(
    string Name,
    string OperatingSystem,
    long FreeBytes,
    int ActiveJobs,
    bool NordVpnInstalled,
    bool NordVpnConnected,
    string? NordVpnCountry,
    string AgentVersion);

public sealed record MachineJobRequest(string Url, string FileName, string? Referrer, string? NordVpnCountry);

public sealed record MachineJob(
    string Id,
    string State,
    long ReceivedBytes,
    long? TotalBytes,
    double BytesPerSecond,
    string? Error,
    string? NordVpnCountry);

/// <summary>Talks to one machine's download agent over HTTP with its access token.</summary>
public sealed class MachineClient
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly HttpClient Shared = new(new SocketsHttpHandler
    {
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        AutomaticDecompression = System.Net.DecompressionMethods.None
    })
    {
        Timeout = Timeout.InfiniteTimeSpan
    };

    private readonly DownloadMachine _machine;
    private readonly Uri _base;

    public MachineClient(DownloadMachine machine)
    {
        _machine = machine;
        if (!Uri.TryCreate(machine.Address.TrimEnd('/') + "/", UriKind.Absolute, out var baseUri) ||
            baseUri.Scheme is not ("http" or "https"))
            throw new InvalidOperationException($"The address of “{machine.Name}” is not a valid HTTP or HTTPS address.");
        _base = baseUri;
    }

    private HttpRequestMessage Request(HttpMethod method, string path)
    {
        var request = new HttpRequestMessage(method, new Uri(_base, path));
        if (!string.IsNullOrEmpty(_machine.AccessToken))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _machine.AccessToken);
        return request;
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response, CancellationToken token)
    {
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
            throw new HttpRequestException(response.StatusCode == System.Net.HttpStatusCode.Unauthorized
                ? "The download machine refused the access token."
                : $"The download machine answered {(int)response.StatusCode}: {body.Trim()}", null, response.StatusCode);
        }
        return await response.Content.ReadFromJsonAsync<T>(Json, token).ConfigureAwait(false)
               ?? throw new InvalidDataException("The download machine sent an empty answer.");
    }

    public async Task<MachineStatus> GetStatusAsync(CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        using var request = Request(HttpMethod.Get, "api/status");
        using var response = await Shared.SendAsync(request, timeout.Token).ConfigureAwait(false);
        return await ReadAsync<MachineStatus>(response, timeout.Token).ConfigureAwait(false);
    }

    public async Task<MachineJob> StartJobAsync(MachineJobRequest job, CancellationToken token)
    {
        using var request = Request(HttpMethod.Post, "api/jobs");
        request.Content = JsonContent.Create(job, options: Json);
        using var response = await Shared.SendAsync(request, token).ConfigureAwait(false);
        return await ReadAsync<MachineJob>(response, token).ConfigureAwait(false);
    }

    public async Task<MachineJob> GetJobAsync(string id, CancellationToken token)
    {
        using var request = Request(HttpMethod.Get, $"api/jobs/{Uri.EscapeDataString(id)}");
        using var response = await Shared.SendAsync(request, token).ConfigureAwait(false);
        return await ReadAsync<MachineJob>(response, token).ConfigureAwait(false);
    }

    /// <summary>Opens the finished file, from the given offset, for the copy back to this computer.</summary>
    public async Task<HttpResponseMessage> OpenFileAsync(string id, long offset, CancellationToken token)
    {
        var request = Request(HttpMethod.Get, $"api/jobs/{Uri.EscapeDataString(id)}/file");
        if (offset > 0) request.Headers.Range = new RangeHeaderValue(offset, null);
        var response = await Shared.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            var code = (int)response.StatusCode;
            response.Dispose();
            throw new HttpRequestException($"The download machine could not send the finished file ({code}).");
        }
        return response;
    }

    public async Task DeleteJobAsync(string id, CancellationToken token)
    {
        using var request = Request(HttpMethod.Delete, $"api/jobs/{Uri.EscapeDataString(id)}");
        using var response = await Shared.SendAsync(request, token).ConfigureAwait(false);
    }
}
