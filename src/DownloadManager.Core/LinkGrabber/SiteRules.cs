using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DownloadManager.Core.LinkGrabber;

/// <summary>What a site rule found for a link: one direct file, or several links to collect instead.</summary>
public sealed record ResolvedLink(string Rule, Uri? Direct, string? FileName, IReadOnlyList<Uri> Expanded);

/// <summary>
/// Site rules that turn share pages into direct file links. They follow the behaviour of the
/// matching JDownloader plugins (DropboxCom, GoogleDrive, OneDriveLiveCom, PixeldrainCom,
/// MediafireCom, WeTransferCom, ArchiveOrgCrawler, PastebinCom, SourceForgeNet and the GitHub
/// release handling) for public items that need no account.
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
    private static readonly Regex GitHubBlob = new(@"^/([^/]+)/([^/]+)/(?:blob|raw)/(.+)$", RegexOptions.Compiled);
    private static readonly Regex GitLabBlob = new(@"^/(.+?)/-/(?:blob|raw)/(.+)$", RegexOptions.Compiled);
    private static readonly Regex ArchiveItem = new(@"^/details/([A-Za-z0-9._-]+)/?$", RegexOptions.Compiled);
    private static readonly Regex PastebinId = new(@"^/(?:raw/)?([A-Za-z0-9]{8})/?$", RegexOptions.Compiled);
    private static readonly Regex SourceForgeFile = new(@"^/projects/([^/]+)/files/(.+?)(?:/download)?/?$", RegexOptions.Compiled);
    private static readonly Regex WeTransferPath = new(@"^/downloads/([0-9a-f]{20,})/(?:[0-9a-f]{20,}/)?([0-9a-f]{6,})", RegexOptions.Compiled | RegexOptions.IgnoreCase);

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
        if (host == "github.com" && GitHubBlob.IsMatch(link.AbsolutePath)) return "GitHub file";
        if (host == "gitlab.com" && GitLabBlob.IsMatch(link.AbsolutePath)) return "GitLab file";
        if (host is "archive.org" or "www.archive.org" && ArchiveItem.IsMatch(link.AbsolutePath)) return "Internet Archive";
        if (host is "pastebin.com" or "www.pastebin.com" && PastebinId.IsMatch(link.AbsolutePath)) return "Pastebin";
        if (host is "sourceforge.net" or "www.sourceforge.net" && SourceForgeFile.IsMatch(link.AbsolutePath)) return "SourceForge";
        if (host is "we.tl" || (host is "wetransfer.com" or "www.wetransfer.com" && link.AbsolutePath.StartsWith("/downloads/"))) return "WeTransfer";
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
            "GitHub file" => GitHubFile(link),
            "GitLab file" => GitLabFile(link),
            "Internet Archive" => await ArchiveAsync(link, token).ConfigureAwait(false),
            "Pastebin" => Pastebin(link),
            "SourceForge" => SourceForge(link),
            "WeTransfer" => await WeTransferAsync(link, token).ConfigureAwait(false),
            _ => null
        };
    }

    private static ResolvedLink GitHubFile(Uri link)
    {
        // blob/<ref>/<path> pages show the file; raw.githubusercontent.com serves it.
        var match = GitHubBlob.Match(link.AbsolutePath);
        var direct = new Uri($"https://raw.githubusercontent.com/{match.Groups[1].Value}/{match.Groups[2].Value}/{match.Groups[3].Value}");
        return new ResolvedLink("GitHub file", direct, Uri.UnescapeDataString(Path.GetFileName(direct.AbsolutePath)), []);
    }

    private static ResolvedLink GitLabFile(Uri link)
    {
        var match = GitLabBlob.Match(link.AbsolutePath);
        var direct = new Uri($"https://gitlab.com/{match.Groups[1].Value}/-/raw/{match.Groups[2].Value}");
        return new ResolvedLink("GitLab file", direct, Uri.UnescapeDataString(Path.GetFileName(direct.AbsolutePath)), []);
    }

    private static ResolvedLink Pastebin(Uri link)
    {
        var id = PastebinId.Match(link.AbsolutePath).Groups[1].Value;
        return new ResolvedLink("Pastebin", new Uri($"https://pastebin.com/raw/{id}"), id + ".txt", []);
    }

    private static ResolvedLink SourceForge(Uri link)
    {
        // downloads.sourceforge.net redirects to a mirror that serves the file.
        var match = SourceForgeFile.Match(link.AbsolutePath);
        var direct = new Uri($"https://downloads.sourceforge.net/project/{match.Groups[1].Value}/{match.Groups[2].Value}");
        return new ResolvedLink("SourceForge", direct, Uri.UnescapeDataString(Path.GetFileName(direct.AbsolutePath)), []);
    }

    private static async Task<ResolvedLink?> ArchiveAsync(Uri link, CancellationToken token)
    {
        // An item page expands into the item's original files, read from the public metadata API.
        var id = ArchiveItem.Match(link.AbsolutePath).Groups[1].Value;
        using var response = await Client.GetAsync($"https://archive.org/metadata/{Uri.EscapeDataString(id)}", token).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) return null;
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token).ConfigureAwait(false));
        if (!document.RootElement.TryGetProperty("files", out var files)) return null;
        var found = new List<Uri>();
        foreach (var file in files.EnumerateArray())
        {
            if (!file.TryGetProperty("name", out var name) || name.GetString() is not { Length: > 0 } fileName) continue;
            if (file.TryGetProperty("source", out var source) && source.GetString() != "original") continue;
            var path = string.Join('/', fileName.Split('/').Select(Uri.EscapeDataString));
            found.Add(new Uri($"https://archive.org/download/{Uri.EscapeDataString(id)}/{path}"));
        }
        return found.Count == 0 ? null : new ResolvedLink("Internet Archive", null, null, found);
    }

    private static async Task<ResolvedLink?> WeTransferAsync(Uri link, CancellationToken token)
    {
        // Short we.tl links redirect to /downloads/<transfer>/<hash>; the download API returns a link to the whole transfer.
        var page = link;
        if (link.Host == "we.tl")
        {
            using var redirect = await Client.GetAsync(link, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
            page = redirect.RequestMessage?.RequestUri ?? link;
        }
        var match = WeTransferPath.Match(page.AbsolutePath);
        if (!match.Success) return null;
        using var request = new HttpRequestMessage(HttpMethod.Post, $"https://wetransfer.com/api/v4/transfers/{match.Groups[1].Value}/download")
        {
            Content = new StringContent(JsonSerializer.Serialize(new { security_hash = match.Groups[2].Value, intent = "entire_transfer" }),
                System.Text.Encoding.UTF8, "application/json")
        };
        request.Headers.Referrer = page;
        using var response = await Client.SendAsync(request, token).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) return null;
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token).ConfigureAwait(false));
        if (!document.RootElement.TryGetProperty("direct_link", out var direct) || !Uri.TryCreate(direct.GetString(), UriKind.Absolute, out var uri))
            return null;
        return new ResolvedLink("WeTransfer", uri, null, []);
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
