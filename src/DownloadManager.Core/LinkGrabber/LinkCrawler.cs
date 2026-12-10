using System.ComponentModel;
using System.Net;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using DownloadManager.Core.Downloads;
using DownloadManager.Core.Plugins;

namespace DownloadManager.Core.LinkGrabber;

public enum LinkStatus
{
    Checking,
    Online,
    Offline,
    Unknown
}

/// <summary>One link collected by the LinkGrabber, before it is added to the download queue.</summary>
public sealed class GrabbedLink : INotifyPropertyChanged
{
    private string _fileName;
    private long? _size;
    private LinkStatus _status = LinkStatus.Checking;
    private string? _statusDetail;
    private DownloadCategory _category;
    private bool _selected = true;
    private bool _visible = true;
    private string? _contentType;

    public GrabbedLink(Uri source, string fileName)
    {
        Source = source;
        _fileName = fileName;
        _category = DownloadClassifier.From(new DownloadCandidate(source, fileName));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public Uri Source { get; }
    public string Host => Source.Host;
    public string FileName { get => _fileName; set => Set(ref _fileName, value); }
    public long? Size { get => _size; set { Set(ref _size, value); Raise(nameof(SizeText)); } }
    public LinkStatus Status { get => _status; set { Set(ref _status, value); Raise(nameof(StatusText)); } }
    public string? StatusDetail { get => _statusDetail; set => Set(ref _statusDetail, value); }
    public DownloadCategory Category { get => _category; set => Set(ref _category, value); }
    public bool Selected { get => _selected; set => Set(ref _selected, value); }
    public bool Visible { get => _visible; set => Set(ref _visible, value); }
    public string? ContentType { get => _contentType; set => Set(ref _contentType, value); }

    public string SizeText => Size is { } bytes ? FormatBytes(bytes) : "Size unknown";
    public string StatusText => Status switch
    {
        LinkStatus.Checking => "Checking…",
        LinkStatus.Online => "Online",
        LinkStatus.Offline => "Offline",
        _ => "Unknown"
    };

    public static string FormatBytes(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        var value = (double)Math.Max(0, bytes);
        var unit = 0;
        while (value >= 1024 && unit < units.Length - 1) { value /= 1024; unit++; }
        return $"{value:0.##} {units[unit]}";
    }

    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        Raise(name!);
    }

    private void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

/// <summary>
/// Finds links in pasted text and checks each one before it is queued. This is a first slice of the
/// JDownloader LinkGrabber: direct HTTP links and the hoster plugins in <see cref="HosterPluginRegistry"/>.
/// Container files, folder links and per-host decrypter plugins are not supported yet.
/// </summary>
public static class LinkCrawler
{
    private static readonly Regex UrlPattern = new(
        @"https?://[^\s""'<>()\[\]{}]+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled,
        TimeSpan.FromSeconds(1));

    private static readonly HttpClient Client = new(new SocketsHttpHandler
    {
        AutomaticDecompression = DecompressionMethods.None,
        AllowAutoRedirect = true,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    })
    {
        Timeout = TimeSpan.FromSeconds(20)
    };

    /// <summary>Returns every distinct HTTP or HTTPS link in the text, in the order it appears.</summary>
    public static IReadOnlyList<Uri> ExtractLinks(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return [];
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var links = new List<Uri>();
        try
        {
            foreach (Match match in UrlPattern.Matches(text))
            {
                var value = match.Value.TrimEnd('.', ',', ';', ':', '!', '?');
                if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")) continue;
                if (seen.Add(uri.AbsoluteUri)) links.Add(uri);
            }
        }
        catch (RegexMatchTimeoutException)
        {
        }
        return links;
    }

    /// <summary>The file name a link suggests before it is checked.</summary>
    public static string SuggestFileName(Uri source)
    {
        var pluginName = HosterPluginRegistry.Default.GetSuggestedFileName(source);
        if (!string.IsNullOrWhiteSpace(pluginName)) return pluginName;
        var name = Uri.UnescapeDataString(Path.GetFileName(source.AbsolutePath));
        return string.IsNullOrWhiteSpace(name) ? source.Host : name;
    }

    /// <summary>The package a link belongs to.</summary>
    public static string PackageNameFor(GrabbedLink link)
    {
        // Multi-part sets (name.part1.rar, name.cd2.iso, name.001) share a package; other files group by host.
        var stem = Path.GetFileNameWithoutExtension(link.FileName);
        var shared = Regex.Replace(stem, @"([._ -]?(part|cd|disc|vol)[._ -]?\d+|\.\d{3})$", string.Empty, RegexOptions.IgnoreCase);
        return shared.Length > 0 && shared.Length < stem.Length ? shared : link.Host;
    }

    /// <summary>Checks whether a link is reachable and reads its size, type and file name.</summary>
    public static async Task CheckAsync(GrabbedLink link, CancellationToken token)
    {
        link.Status = LinkStatus.Checking;
        try
        {
            if (HosterPluginRegistry.Default.CanHandle(link.Source))
            {
                link.Status = LinkStatus.Unknown;
                link.StatusDetail = "Handled by a site plugin when the download starts.";
                return;
            }

            using var head = new HttpRequestMessage(HttpMethod.Head, link.Source);
            using var response = await Client.SendAsync(head, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
            if (response.StatusCode is HttpStatusCode.MethodNotAllowed or HttpStatusCode.NotImplemented or HttpStatusCode.Forbidden)
            {
                await CheckWithRangeAsync(link, token).ConfigureAwait(false);
                return;
            }
            Apply(link, response, response.Content.Headers.ContentLength);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            link.Status = LinkStatus.Offline;
            link.StatusDetail = exception is TaskCanceledException ? "The server did not answer in time." : exception.Message;
        }
    }

    private static async Task CheckWithRangeAsync(GrabbedLink link, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, link.Source);
        request.Headers.Range = new RangeHeaderValue(0, 0);
        using var response = await Client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
        Apply(link, response, response.Content.Headers.ContentRange?.Length ?? response.Content.Headers.ContentLength);
    }

    private static void Apply(GrabbedLink link, HttpResponseMessage response, long? size)
    {
        if (!response.IsSuccessStatusCode)
        {
            link.Status = LinkStatus.Offline;
            link.StatusDetail = $"The server answered {(int)response.StatusCode} {response.ReasonPhrase}.";
            return;
        }
        var headerName = response.Content.Headers.ContentDisposition?.FileNameStar ??
                         response.Content.Headers.ContentDisposition?.FileName;
        if (!string.IsNullOrWhiteSpace(headerName))
            link.FileName = Path.GetFileName(headerName.Trim('"'));
        link.ContentType = response.Content.Headers.ContentType?.MediaType;
        link.Size = size is > 0 ? size : null;
        link.Category = DownloadClassifier.From(new DownloadCandidate(link.Source, link.FileName, link.ContentType, link.Size));
        link.Status = link.Size is null ? LinkStatus.Unknown : LinkStatus.Online;
        link.StatusDetail = link.Size is null ? "Online, but the server did not say how large the file is." : null;
    }
}
