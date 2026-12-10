using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DownloadManager.Core.LinkGrabber;

/// <summary>What a site rule found for a link: one direct file, or several links to collect instead.</summary>
public sealed record ResolvedLink(string Rule, Uri? Direct, string? FileName, IReadOnlyList<Uri> Expanded);

/// <summary>
/// Site rules that turn share pages into direct file links. They follow the behaviour of the
/// matching JDownloader plugins (DropboxCom, GoogleDrive, OneDriveLiveCom, PixeldrainCom,
/// MediafireCom and the GitHub release handling) for public items that need no account.
/// They are independent C# implementations, not copies of the Java sources.
/// </summary>
public static class SiteRules
{
    private static readonly HttpClient Client = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = true,
        AutomaticDecompression = DecompressionMethods.All,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    })
    {
        Timeout = TimeSpan.FromSeconds(25)
    };

    static SiteRules()
    {
        Client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) DownloadManager/1.0");
    }

    private static readonly Regex GoogleFileId = new(@"(?:/file/d/|[?&]id=|/open\?id=)([A-Za-z0-9_-]{20,})", RegexOptions.Compiled);
    private static readonly Regex GitHubRepo = new(@"^/([^/]+)/([^/]+)/releases(?:/(latest|tag/([^/]+)))?/?$", RegexOptions.Compiled);
    private static readonly Regex MediaFireButton = new(
        @"href\s*=\s*""(https?://download\d*\.mediafire\.com/[^""]+)""", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>The name of the rule that handles this link, or null when no rule applies.</summary>
    public static string? RuleFor(Uri link)
    {
        var host = link.Host.ToLowerInvariant();
        if (host is "www.dropbox.com" or "dropbox.com" && (link.AbsolutePath.StartsWith("/s/") || link.AbsolutePath.StartsWith("/scl/fi/"))) return "Dropbox";
        if (host is "drive.google.com" or "docs.google.com" && GoogleFileId.IsMatch(link.PathAndQuery)) return "Google Drive";
        if (host is "1drv.ms" or "onedrive.live.com") return "OneDrive";
        if (host is "pixeldrain.com" or "www.pixeldrain.com" && Regex.IsMatch(link.AbsolutePath, @"^/(u|api/file)/[A-Za-z0-9]+")) return "Pixeldrain";
        if (host is "www.mediafire.com" or "mediafire.com" && link.AbsolutePath.StartsWith("/file/")) return "MediaFire";
        if (host == "github.com" && GitHubRepo.IsMatch(link.AbsolutePath)) return "GitHub release";
        return null;
    }

    public static async Task<ResolvedLink?> ResolveAsync(Uri link, CancellationToken token)
    {
        var rule = RuleFor(link);
        return rule switch
        {
            "Dropbox" => Dropbox(link),
            "Google Drive" => GoogleDrive(link),
            "OneDrive" => OneDrive(link),
            "Pixeldrain" => Pixeldrain(link),
            "MediaFire" => await MediaFireAsync(link, token).ConfigureAwait(false),
            "GitHub release" => await GitHubAsync(link, token).ConfigureAwait(false),
            _ => null
        };
    }

    private static ResolvedLink Dropbox(Uri link)
    {
        // Public Dropbox items download directly when dl=1 replaces the preview flag.
        var query = Regex.Replace(link.Query.TrimStart('?'), @"(^|&)(dl|raw)=\d", string.Empty).Trim('&');
        var builder = new UriBuilder(link) { Query = string.IsNullOrEmpty(query) ? "dl=1" : query + "&dl=1" };
        return new ResolvedLink("Dropbox", builder.Uri, Uri.UnescapeDataString(Path.GetFileName(link.AbsolutePath)), []);
    }

    private static ResolvedLink GoogleDrive(Uri link)
    {
        var id = GoogleFileId.Match(link.PathAndQuery).Groups[1].Value;
        // confirm=t skips the large-file virus-scan page for public files.
        var direct = new Uri($"https://drive.usercontent.google.com/download?id={id}&export=download&confirm=t");
        return new ResolvedLink("Google Drive", direct, null, []);
    }

    private static ResolvedLink OneDrive(Uri link)
    {
        // The OneDrive shares API accepts any public sharing link encoded as "u!" plus base64url.
        var encoded = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(link.AbsoluteUri))
            .TrimEnd('=').Replace('/', '_').Replace('+', '-');
        return new ResolvedLink("OneDrive", new Uri($"https://api.onedrive.com/v1.0/shares/u!{encoded}/root/content"), null, []);
    }

    private static ResolvedLink Pixeldrain(Uri link)
    {
        var id = Regex.Match(link.AbsolutePath, @"^/(?:u|api/file)/([A-Za-z0-9]+)").Groups[1].Value;
        return new ResolvedLink("Pixeldrain", new Uri($"https://pixeldrain.com/api/file/{id}?download"), null, []);
    }

    private static async Task<ResolvedLink?> MediaFireAsync(Uri link, CancellationToken token)
    {
        var html = await Client.GetStringAsync(link, token).ConfigureAwait(false);
        var match = MediaFireButton.Match(html);
        if (!match.Success) return null;
        var direct = new Uri(WebUtility.HtmlDecode(match.Groups[1].Value));
        return new ResolvedLink("MediaFire", direct, Uri.UnescapeDataString(Path.GetFileName(direct.AbsolutePath)), []);
    }

    private static async Task<ResolvedLink?> GitHubAsync(Uri link, CancellationToken token)
    {
        // A releases page expands to every asset of the latest (or the named) release.
        var match = GitHubRepo.Match(link.AbsolutePath);
        var owner = match.Groups[1].Value;
        var repo = match.Groups[2].Value;
        var api = match.Groups[4].Success
            ? $"https://api.github.com/repos/{owner}/{repo}/releases/tags/{Uri.EscapeDataString(match.Groups[4].Value)}"
            : $"https://api.github.com/repos/{owner}/{repo}/releases/latest";
        using var request = new HttpRequestMessage(HttpMethod.Get, api);
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var response = await Client.SendAsync(request, token).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) return null;
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token).ConfigureAwait(false));
        var assets = new List<Uri>();
        if (document.RootElement.TryGetProperty("assets", out var list))
            foreach (var asset in list.EnumerateArray())
                if (asset.TryGetProperty("browser_download_url", out var url) && Uri.TryCreate(url.GetString(), UriKind.Absolute, out var uri))
                    assets.Add(uri);
        return assets.Count == 0 ? null : new ResolvedLink("GitHub release", null, null, assets);
    }
}
