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
    Unknown,
    /// <summary>The site asks for a captcha or a browser check, which the user completes in their browser.</summary>
    NeedsBrowser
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
    private Uri? _directUri;
    private string? _rule;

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
    /// <summary>What the Packagizer decided for this link, or null when no rule matched.</summary>
    public PackagizerResult? Packagizer { get; set; }
    /// <summary>A checksum that came with the link, such as from a Metalink, as "SHA-256:hex".</summary>
    public string? ExpectedHash { get; set; }
    /// <summary>Other addresses for the same file, tried when this one is offline.</summary>
    public IReadOnlyList<Uri> Mirrors { get; set; } = [];
    public string? ContentType { get => _contentType; set => Set(ref _contentType, value); }
    /// <summary>The direct file address a site rule found; null when the link itself is the file.</summary>
    public Uri? DirectUri { get => _directUri; set => Set(ref _directUri, value); }
    /// <summary>The site rule that resolved this link, such as "Dropbox".</summary>
    public string? Rule { get => _rule; set { Set(ref _rule, value); Raise(nameof(HasRule)); } }
    public bool HasRule => !string.IsNullOrEmpty(_rule);
    /// <summary>True when the check found a web page rather than a file.</summary>
    public bool IsPage => Status is LinkStatus.Online or LinkStatus.Unknown && ContentType is "text/html" or "application/xhtml+xml" && DirectUri is null;
    public Uri DownloadUri => DirectUri ?? Source;

    public string SizeText => Size is { } bytes ? FormatBytes(bytes) : "Size unknown";
    public string StatusText => Status switch
    {
        LinkStatus.Checking => "Checking…",
        LinkStatus.Online => "Online",
        LinkStatus.Offline => "Offline",
        LinkStatus.NeedsBrowser => "Needs your browser",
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
        Proxy = Network.AppProxy.Instance,
        UseProxy = true,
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

    private static readonly Regex HrefPattern = new(@"(?:href|src)\s*=\s*[""']([^""'#]+)[""']",
        RegexOptions.IgnoreCase | RegexOptions.Compiled, TimeSpan.FromSeconds(2));

    private static readonly HashSet<string> FileExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".zip", ".7z", ".rar", ".tar", ".gz", ".tgz", ".bz2", ".xz", ".iso", ".img", ".dmg", ".exe", ".msi", ".msix", ".apk",
        ".deb", ".rpm", ".appimage", ".mp4", ".mkv", ".webm", ".mov", ".avi", ".m4v", ".mp3", ".flac", ".wav", ".m4a", ".ogg",
        ".opus", ".pdf", ".epub", ".mobi", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".txt", ".csv", ".json",
        ".jpg", ".jpeg", ".png", ".gif", ".webp", ".svg", ".psd", ".torrent", ".bin", ".cue"
    };

    /// <summary>
    /// Deep crawl: reads a web page (up to 4 MB) and returns links on it that point to files, or that a
    /// site rule understands. Links are made absolute against the page address.
    /// </summary>
    public static async Task<IReadOnlyList<Uri>> CrawlPageAsync(Uri page, CancellationToken token)
    {
        using var response = await Client.GetAsync(page, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) return [];
        var baseUri = response.RequestMessage?.RequestUri ?? page;
        await using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        var buffer = new byte[4 * 1024 * 1024];
        var length = 0;
        int read;
        while (length < buffer.Length && (read = await stream.ReadAsync(buffer.AsMemory(length), token).ConfigureAwait(false)) > 0) length += read;
        var html = System.Text.Encoding.UTF8.GetString(buffer, 0, length);
        var found = new List<Uri>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        try
        {
            foreach (Match match in HrefPattern.Matches(html))
            {
                var value = System.Net.WebUtility.HtmlDecode(match.Groups[1].Value.Trim());
                if (!Uri.TryCreate(baseUri, value, out var uri) || uri.Scheme is not ("http" or "https")) continue;
                var isFile = FileExtensions.Contains(Path.GetExtension(uri.AbsolutePath));
                if (!isFile && SiteRules.RuleFor(uri) is null) continue;
                if (seen.Add(uri.AbsoluteUri)) found.Add(uri);
            }
        }
        catch (RegexMatchTimeoutException)
        {
        }
        foreach (var uri in ExtractLinks(html))
            if ((FileExtensions.Contains(Path.GetExtension(uri.AbsolutePath)) || SiteRules.RuleFor(uri) is not null) && seen.Add(uri.AbsoluteUri))
                found.Add(uri);
        return found;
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
            if (link.DirectUri is null && HosterPluginRegistry.Default.CanHandle(link.Source))
            {
                link.Status = LinkStatus.Unknown;
                link.StatusDetail = "Handled by a site plugin when the download starts.";
                return;
            }

            using var head = new HttpRequestMessage(HttpMethod.Head, link.DownloadUri);
            Accounts.HostAccounts.Apply(head);
            using var response = await Client.SendAsync(head, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
            if (IsChallengeHeader(response))
            {
                MarkNeedsBrowser(link);
                return;
            }
            if (response.StatusCode is HttpStatusCode.MethodNotAllowed or HttpStatusCode.NotImplemented or HttpStatusCode.Forbidden or HttpStatusCode.ServiceUnavailable or (HttpStatusCode)429)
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
        using var request = new HttpRequestMessage(HttpMethod.Get, link.DownloadUri);
        request.Headers.Range = new RangeHeaderValue(0, 0);
        Accounts.HostAccounts.Apply(request);
        using var response = await Client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
        if (await IsChallengeAsync(response, token).ConfigureAwait(false))
        {
            MarkNeedsBrowser(link);
            return;
        }
        Apply(link, response, response.Content.Headers.ContentRange?.Length ?? response.Content.Headers.ContentLength);
    }

    /// <summary>Markers that only appear on captcha and browser-check pages, not on ordinary pages that mention captchas.</summary>
    private static readonly string[] ChallengeMarkers =
        ["g-recaptcha", "h-captcha", "cf-turnstile", "/cdn-cgi/challenge-platform/", "data-sitekey=", "captcha-delivery.com"];

    private static bool IsChallengeHeader(HttpResponseMessage response) =>
        response.Headers.TryGetValues("cf-mitigated", out var values) && values.Any(value => value.Contains("challenge", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// True when the answer is a captcha or a browser check. Like JDownloader's browser solver, the app does not
    /// solve these itself: the user completes them in their own browser, whose extension sends the file back.
    /// </summary>
    public static async Task<bool> IsChallengeAsync(HttpResponseMessage response, CancellationToken token)
    {
        if (IsChallengeHeader(response)) return true;
        if (response.Content.Headers.ContentType?.MediaType is not ("text/html" or "application/xhtml+xml")) return false;
        if (response.IsSuccessStatusCode && response.StatusCode != HttpStatusCode.OK) return false;
        await using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        var buffer = new char[256 * 1024];
        using var reader = new StreamReader(stream);
        var read = await reader.ReadBlockAsync(buffer.AsMemory(), token).ConfigureAwait(false);
        var page = new string(buffer, 0, read);
        return ChallengeMarkers.Any(marker => page.Contains(marker, StringComparison.OrdinalIgnoreCase));
    }

    private static void MarkNeedsBrowser(GrabbedLink link)
    {
        link.Status = LinkStatus.NeedsBrowser;
        link.Selected = false;
        link.StatusDetail = "The site asks for a captcha or a browser check. Open it in your browser; the browser extension sends the file back here.";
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
        if (string.IsNullOrWhiteSpace(headerName) && link.DirectUri is not null && response.RequestMessage?.RequestUri is { } finalUri &&
            Path.HasExtension(finalUri.AbsolutePath))
            link.FileName = Uri.UnescapeDataString(Path.GetFileName(finalUri.AbsolutePath));
        link.Category = DownloadClassifier.From(new DownloadCandidate(link.Source, link.FileName, link.ContentType, link.Size));
        link.Status = link.Size is null ? LinkStatus.Unknown : LinkStatus.Online;
        link.StatusDetail = link.Size is null ? "Online, but the server did not say how large the file is." : null;
    }
}
