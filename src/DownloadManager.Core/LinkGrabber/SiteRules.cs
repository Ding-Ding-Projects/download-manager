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
        Proxy = Network.AppProxy.Instance,
        UseProxy = true,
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
    private static readonly Regex GoogleDoc = new(@"^/(document|spreadsheets|presentation)/d/([A-Za-z0-9_-]{20,})", RegexOptions.Compiled);
    private static readonly Regex FilebinBin = new(@"^/(?:qr/)?([a-z0-9]{12,})/?$", RegexOptions.Compiled);
    private static readonly Regex HuggingFaceBlob = new(@"^/(.+?)/(?:blob|resolve)/([^/]+)/(.+)$", RegexOptions.Compiled);
    private static readonly Regex HuggingFaceRepo = new(@"^/(datasets/|spaces/)?([A-Za-z0-9][\w.-]*)/([\w.-]+)/?$", RegexOptions.Compiled);
    private static readonly Regex CodebergSource = new(@"^/([^/]+)/([^/]+)/src/(branch|tag|commit)/(.+)$", RegexOptions.Compiled);
    private static readonly Regex BitbucketSource = new(@"^/([^/]+)/([^/]+)/src/([^/]+)/(.+)$", RegexOptions.Compiled);
    private static readonly Regex PyPiProject = new(@"^/project/([A-Za-z0-9._-]+)(?:/([A-Za-z0-9._+!-]+))?/?$", RegexOptions.Compiled);
    private static readonly Regex NpmPackage = new(@"^/package/((?:@[a-z0-9._-]+/)?[a-z0-9._-]+)(?:/v/([0-9A-Za-z.+-]+))?/?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex CratePage = new(@"^/crates/([A-Za-z0-9_-]+)(?:/([0-9A-Za-z.+-]+))?/?$", RegexOptions.Compiled);
    private static readonly Regex ShortId = new(@"^/([A-Za-z0-9]{4,})/?$", RegexOptions.Compiled);
    private static readonly Regex FreeTransfer = new(@"^/([A-Za-z0-9]{2,})/?$", RegexOptions.Compiled);
    private static readonly Regex ZenodoRecord = new(@"^/(?:records|record)/(\d+)/?$", RegexOptions.Compiled);
    private static readonly string[] HuggingFaceReserved = ["docs", "blog", "models", "datasets", "spaces", "pricing", "login", "join", "settings", "papers", "collections", "organizations", "tasks", "learn", "api", "posts", "enterprise", "chat"];

    private static readonly Regex GitHubBlob = new(@"^/([^/]+)/([^/]+)/(?:blob|raw)/(.+)$", RegexOptions.Compiled);
    private static readonly Regex GitLabBlob = new(@"^/(.+?)/-/(?:blob|raw)/(.+)$", RegexOptions.Compiled);
    private static readonly Regex ArchiveItem = new(@"^/details/([A-Za-z0-9._-]+)/?$", RegexOptions.Compiled);
    private static readonly Regex PastebinId = new(@"^/(?:raw/)?([A-Za-z0-9]{8})/?$", RegexOptions.Compiled);
    private static readonly Regex SourceForgeFile = new(@"^/projects/([^/]+)/files/(.+?)(?:/download)?/?$", RegexOptions.Compiled);
    private static readonly Regex WeTransferPath = new(@"^/downloads/([0-9a-f]{20,})/(?:[0-9a-f]{20,}/)?([0-9a-f]{6,})", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex SendspaceFile = new(@"^/file/([a-z0-9]+)/?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex SendspaceButton = new(@"<a[^>]+id=""download_button""[^>]+href=""(https?://[^""]+)""", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex SendspaceDirect = new(@"""(https?://fs\d+n\d+\.sendspace\.com/dl/[a-z0-9]+/[a-z0-9]+/[a-z0-9]+/[^""]+)""", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex StreamableVideo = new(@"^/(?:[eos]/)?([a-z0-9]{3,})/?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    // Imgur image ids are 5 or 7 characters; longer ids are thumbnails, as JDownloader's ImgurComHoster notes.
    private static readonly Regex ImgurImage = new(@"^/([A-Za-z0-9]{5}|[A-Za-z0-9]{7})(?:\.[a-z0-9]{3,4})?/?$", RegexOptions.Compiled);
    private static readonly Regex OgVideo = new(@"<meta[^>]+property=""og:video(?::secure_url)?""[^>]+content=""(https://[^""]+)""", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex OgImage = new(@"<meta[^>]+property=""og:image""[^>]+content=""(https://[^""]+)""", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex GiphyPage = new(@"^/(?:gifs/(?:[A-Za-z0-9-]+-)?([A-Za-z0-9]+)|media/([A-Za-z0-9]+))", RegexOptions.Compiled);
    private static readonly Regex ImgbbPage = new(@"^/([A-Za-z0-9]{5,10})/?$", RegexOptions.Compiled);
    private static readonly Regex ImgbbDownload = new(@"href\s*=\s*""(https?://[^""]+)""[^>]*download\s*=", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex SoundgasmPage = new(@"^/u/[^/]+/[^/]+/?$", RegexOptions.Compiled);
    private static readonly Regex SoundgasmMedia = new(@"(https?://media\.soundgasm\.net/sounds/[a-f0-9]+\.(?:ogg|m4a|mp3))", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex SoundgasmTitle = new(@"""title""\s*>\s*(.*?)\s*<", RegexOptions.Compiled);
    private static readonly Regex YandexPublic = new(@"^/(?:d|i)/[A-Za-z0-9_-]+", RegexOptions.Compiled);

    private static readonly Regex RedgifsWatch = new(@"^/watch/([A-Za-z0-9]+)", RegexOptions.Compiled);
    private static readonly Regex VidyardWatch = new(@"^/watch/([A-Za-z0-9_-]+)", RegexOptions.Compiled);

    private static readonly Regex SwissTransferLink = new(@"^/d/([a-f0-9-]{36})/?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex FilemailTransfer = new(@"^/d/([A-Za-z0-9]+)/?$", RegexOptions.Compiled);

    private static readonly Regex MediaFireButton = new(
        @"href\s*=\s*""(https?://download\d*\.mediafire\.com/[^""]+)""", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>The name of the rule that handles this link, or null when no rule applies.</summary>
    public static string? RuleFor(Uri link)
    {
        var host = link.Host.ToLowerInvariant();
        if (host is "www.dropbox.com" or "dropbox.com" && (link.AbsolutePath.StartsWith("/s/") || link.AbsolutePath.StartsWith("/scl/fi/"))) return "Dropbox";
        if (host == "docs.google.com" && GoogleDoc.IsMatch(link.AbsolutePath)) return "Google Docs";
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
        if (host is "filebin.net" or "www.filebin.net" && FilebinBin.IsMatch(link.AbsolutePath)) return "Filebin";
        if (host == "huggingface.co" && HuggingFaceBlob.IsMatch(link.AbsolutePath)) return "Hugging Face file";
        if (host == "huggingface.co" && HuggingFaceRepo.IsMatch(link.AbsolutePath)) return "Hugging Face repository";
        if (host == "codeberg.org" && CodebergSource.IsMatch(link.AbsolutePath)) return "Codeberg file";
        if (host == "bitbucket.org" && BitbucketSource.IsMatch(link.AbsolutePath)) return "Bitbucket file";
        if (host is "pypi.org" or "www.pypi.org" && PyPiProject.IsMatch(link.AbsolutePath)) return "PyPI";
        if (host is "www.npmjs.com" or "npmjs.com" && NpmPackage.IsMatch(link.AbsolutePath)) return "npm";
        if (host == "crates.io" && CratePage.IsMatch(link.AbsolutePath)) return "crates.io";
        if (host is "zenodo.org" or "www.zenodo.org" && ZenodoRecord.IsMatch(link.AbsolutePath)) return "Zenodo";
        if (host is "vocaroo.com" or "www.vocaroo.com" or "voca.ro" && ShortId.IsMatch(link.AbsolutePath)) return "Vocaroo";
        if (host is "clyp.it" or "www.clyp.it" && ShortId.IsMatch(link.AbsolutePath)) return "Clyp";
        if (host == "transfert.free.fr" && FreeTransfer.IsMatch(link.AbsolutePath)) return "Free transfert";
        if (host is "www.sendspace.com" or "sendspace.com" && SendspaceFile.IsMatch(link.AbsolutePath)) return "Sendspace";
        if (host is "streamable.com" or "www.streamable.com" && StreamableVideo.IsMatch(link.AbsolutePath)) return "Streamable";
        if (host is "giphy.com" or "www.giphy.com" or "media.giphy.com" or "i.giphy.com" && GiphyPage.IsMatch(link.AbsolutePath)) return "Giphy";
        if (host is "ibb.co" or "imgbb.com" && ImgbbPage.IsMatch(link.AbsolutePath)) return "ImgBB";
        if (host is "soundgasm.net" or "www.soundgasm.net" && SoundgasmPage.IsMatch(link.AbsolutePath)) return "Soundgasm";
        if (host is "yadi.sk" or "disk.yandex.ru" or "disk.yandex.com" or "disk.yandex.by" or "disk.yandex.kz" or "disk.yandex.com.tr" && YandexPublic.IsMatch(link.AbsolutePath)) return "Yandex Disk";
        if (host is "redgifs.com" or "www.redgifs.com" or "v3.redgifs.com" && RedgifsWatch.IsMatch(link.AbsolutePath)) return "RedGIFs";
        if ((host == "vidyard.com" || host.EndsWith(".vidyard.com", StringComparison.Ordinal)) && VidyardWatch.IsMatch(link.AbsolutePath)) return "Vidyard";
        if (host is "swisstransfer.com" or "www.swisstransfer.com" && SwissTransferLink.IsMatch(link.AbsolutePath)) return "SwissTransfer";
        if (host is "filemail.com" or "www.filemail.com" && FilemailTransfer.IsMatch(link.AbsolutePath)) return "Filemail";
        if (host is "imgur.com" or "www.imgur.com" or "i.imgur.com" or "m.imgur.com" && ImgurImage.IsMatch(link.AbsolutePath)) return "Imgur";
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
            "Google Docs" => GoogleDocs(link),
            "Filebin" => Filebin(link),
            "Hugging Face file" => HuggingFaceFile(link),
            "Hugging Face repository" => await HuggingFaceRepositoryAsync(link, token).ConfigureAwait(false),
            "Codeberg file" => Codeberg(link),
            "Bitbucket file" => Bitbucket(link),
            "PyPI" => await PyPiAsync(link, token).ConfigureAwait(false),
            "npm" => await NpmAsync(link, token).ConfigureAwait(false),
            "crates.io" => await CratesAsync(link, token).ConfigureAwait(false),
            "Zenodo" => await ZenodoAsync(link, token).ConfigureAwait(false),
            "Vocaroo" => Vocaroo(link),
            "Clyp" => await ClypAsync(link, token).ConfigureAwait(false),
            "Free transfert" => await FreeTransferAsync(link, token).ConfigureAwait(false),
            "Sendspace" => await SendspaceAsync(link, token).ConfigureAwait(false),
            "Streamable" => await StreamableAsync(link, token).ConfigureAwait(false),
            "Imgur" => await ImgurAsync(link, token).ConfigureAwait(false),
            "Giphy" => Giphy(link),
            "SwissTransfer" => await SwissTransferAsync(link, token).ConfigureAwait(false),
            "Filemail" => await FilemailAsync(link, token).ConfigureAwait(false),
            "RedGIFs" => await RedgifsAsync(link, token).ConfigureAwait(false),
            "Vidyard" => await VidyardAsync(link, token).ConfigureAwait(false),
            "ImgBB" => await ImgbbAsync(link, token).ConfigureAwait(false),
            "Soundgasm" => await SoundgasmAsync(link, token).ConfigureAwait(false),
            "Yandex Disk" => await YandexDiskAsync(link, token).ConfigureAwait(false),
            _ => null
        };
    }

    private static ResolvedLink GoogleDocs(Uri link)
    {
        // Docs, Sheets and Slides export to their Office formats, as JDownloader's GoogleDrive plugin offers.
        var match = GoogleDoc.Match(link.AbsolutePath);
        var id = match.Groups[2].Value;
        var (direct, extension) = match.Groups[1].Value switch
        {
            "spreadsheets" => ($"https://docs.google.com/spreadsheets/d/{id}/export?format=xlsx", ".xlsx"),
            "presentation" => ($"https://docs.google.com/presentation/d/{id}/export/pptx", ".pptx"),
            _ => ($"https://docs.google.com/document/d/{id}/export?format=docx", ".docx")
        };
        return new ResolvedLink("Google Docs", new Uri(direct), id + extension, []);
    }

    private static ResolvedLink Filebin(Uri link)
    {
        // A bin downloads as one ZIP archive of all its files.
        var bin = FilebinBin.Match(link.AbsolutePath).Groups[1].Value;
        return new ResolvedLink("Filebin", new Uri($"https://filebin.net/archive/{bin}/zip"), bin + ".zip", []);
    }

    private static ResolvedLink HuggingFaceFile(Uri link)
    {
        var match = HuggingFaceBlob.Match(link.AbsolutePath);
        var direct = new Uri($"https://huggingface.co/{match.Groups[1].Value}/resolve/{match.Groups[2].Value}/{match.Groups[3].Value}");
        return new ResolvedLink("Hugging Face file", direct, Uri.UnescapeDataString(Path.GetFileName(direct.AbsolutePath)), []);
    }

    private static async Task<ResolvedLink?> HuggingFaceRepositoryAsync(Uri link, CancellationToken token)
    {
        // A model, dataset or Space page expands into every file on its main branch, listed by the public API.
        var match = HuggingFaceRepo.Match(link.AbsolutePath);
        var kind = match.Groups[1].Value.TrimEnd('/');
        var owner = match.Groups[2].Value;
        if (kind.Length == 0 && HuggingFaceReserved.Contains(owner, StringComparer.OrdinalIgnoreCase)) return null;
        var repo = $"{owner}/{match.Groups[3].Value}";
        var api = kind switch { "datasets" => "datasets", "spaces" => "spaces", _ => "models" };
        using var response = await Client.GetAsync($"https://huggingface.co/api/{api}/{repo}", token).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) return null;
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token).ConfigureAwait(false));
        if (!document.RootElement.TryGetProperty("siblings", out var siblings) || siblings.ValueKind != JsonValueKind.Array) return null;
        var prefix = kind.Length == 0 ? repo : $"{kind}/{repo}";
        var files = siblings.EnumerateArray()
            .Select(item => item.TryGetProperty("rfilename", out var name) ? name.GetString() : null)
            .OfType<string>()
            .Select(name => new Uri($"https://huggingface.co/{prefix}/resolve/main/{EscapePath(name)}"))
            .ToList();
        return files.Count == 0 ? null : new ResolvedLink("Hugging Face repository", null, null, files);
    }

    private static ResolvedLink Codeberg(Uri link)
    {
        var match = CodebergSource.Match(link.AbsolutePath);
        var direct = new Uri($"https://codeberg.org/{match.Groups[1].Value}/{match.Groups[2].Value}/raw/{match.Groups[3].Value}/{match.Groups[4].Value}");
        return new ResolvedLink("Codeberg file", direct, Uri.UnescapeDataString(Path.GetFileName(direct.AbsolutePath)), []);
    }

    private static ResolvedLink Bitbucket(Uri link)
    {
        var match = BitbucketSource.Match(link.AbsolutePath);
        var direct = new Uri($"https://bitbucket.org/{match.Groups[1].Value}/{match.Groups[2].Value}/raw/{match.Groups[3].Value}/{match.Groups[4].Value}");
        return new ResolvedLink("Bitbucket file", direct, Uri.UnescapeDataString(Path.GetFileName(direct.AbsolutePath)), []);
    }

    private static async Task<ResolvedLink?> PyPiAsync(Uri link, CancellationToken token)
    {
        // A project page expands into the release's wheels and source archive, from the JSON API.
        var match = PyPiProject.Match(link.AbsolutePath);
        var name = match.Groups[1].Value;
        var api = match.Groups[2].Success
            ? $"https://pypi.org/pypi/{Uri.EscapeDataString(name)}/{Uri.EscapeDataString(match.Groups[2].Value)}/json"
            : $"https://pypi.org/pypi/{Uri.EscapeDataString(name)}/json";
        using var document = await GetJsonAsync(api, token).ConfigureAwait(false);
        if (document is null || !document.RootElement.TryGetProperty("urls", out var urls)) return null;
        var files = urls.EnumerateArray()
            .Select(item => item.TryGetProperty("url", out var url) ? url.GetString() : null)
            .Where(url => Uri.TryCreate(url, UriKind.Absolute, out _))
            .Select(url => new Uri(url!))
            .ToList();
        return files.Count == 0 ? null : new ResolvedLink("PyPI", null, null, files);
    }

    private static async Task<ResolvedLink?> NpmAsync(Uri link, CancellationToken token)
    {
        // A package page downloads the tarball of its latest (or named) version from the registry.
        var match = NpmPackage.Match(link.AbsolutePath);
        var name = match.Groups[1].Value;
        var version = match.Groups[2].Success ? match.Groups[2].Value : "latest";
        using var document = await GetJsonAsync($"https://registry.npmjs.org/{name.Replace("/", "%2f")}/{Uri.EscapeDataString(version)}", token).ConfigureAwait(false);
        if (document is null || !document.RootElement.TryGetProperty("dist", out var dist) || !dist.TryGetProperty("tarball", out var tarball)) return null;
        if (!Uri.TryCreate(tarball.GetString(), UriKind.Absolute, out var direct)) return null;
        return new ResolvedLink("npm", direct, Path.GetFileName(direct.AbsolutePath), []);
    }

    private static async Task<ResolvedLink?> CratesAsync(Uri link, CancellationToken token)
    {
        // A crate page downloads the .crate archive of its newest stable (or named) version.
        var match = CratePage.Match(link.AbsolutePath);
        var name = match.Groups[1].Value;
        var version = match.Groups[2].Success ? match.Groups[2].Value : null;
        if (version is null)
        {
            using var document = await GetJsonAsync($"https://crates.io/api/v1/crates/{name}", token).ConfigureAwait(false);
            if (document is null || !document.RootElement.TryGetProperty("crate", out var crate)) return null;
            version = (crate.TryGetProperty("max_stable_version", out var stable) ? stable.GetString() : null)
                      ?? (crate.TryGetProperty("newest_version", out var newest) ? newest.GetString() : null);
            if (string.IsNullOrEmpty(version)) return null;
        }
        var direct = new Uri($"https://static.crates.io/crates/{name}/{name}-{version}.crate");
        return new ResolvedLink("crates.io", direct, $"{name}-{version}.crate", []);
    }

    private static async Task<ResolvedLink?> ZenodoAsync(Uri link, CancellationToken token)
    {
        // A record page expands into every file of the record, from the public records API.
        var id = ZenodoRecord.Match(link.AbsolutePath).Groups[1].Value;
        using var document = await GetJsonAsync($"https://zenodo.org/api/records/{id}", token).ConfigureAwait(false);
        if (document is null || !document.RootElement.TryGetProperty("files", out var entries) || entries.ValueKind != JsonValueKind.Array) return null;
        var files = entries.EnumerateArray()
            .Select(item => item.TryGetProperty("key", out var key) ? key.GetString() : null)
            .OfType<string>()
            .Select(key => new Uri($"https://zenodo.org/records/{id}/files/{EscapePath(key)}?download=1"))
            .ToList();
        return files.Count == 0 ? null : new ResolvedLink("Zenodo", null, null, files);
    }

    private static ResolvedLink Vocaroo(Uri link)
    {
        // A recording page's audio is served as MP3 from the media host, as in JDownloader's VocarooCom plugin.
        var id = ShortId.Match(link.AbsolutePath).Groups[1].Value;
        return new ResolvedLink("Vocaroo", new Uri($"https://media1.vocaroo.com/mp3/{id}"), id + ".mp3", []);
    }

    private static async Task<ResolvedLink?> ClypAsync(Uri link, CancellationToken token)
    {
        // The public playlist API names the clip and gives its MP3 address (ClypIt plugin).
        var id = ShortId.Match(link.AbsolutePath).Groups[1].Value;
        using var document = await GetJsonAsync($"https://api.clyp.it/{id}/playlist", token).ConfigureAwait(false);
        string? title = null, address = null;
        if (document?.RootElement.TryGetProperty("AudioFiles", out var files) == true && files.ValueKind == JsonValueKind.Array && files.GetArrayLength() > 0)
        {
            var first = files[0];
            title = first.TryGetProperty("Title", out var name) ? name.GetString() : null;
            address = (first.TryGetProperty("SecureMp3Url", out var secure) ? secure.GetString() : null)
                      ?? (first.TryGetProperty("Mp3Url", out var plain) ? plain.GetString() : null);
        }
        if (!Uri.TryCreate(address ?? $"https://a.clyp.it/{id}.mp3", UriKind.Absolute, out var direct)) return null;
        var fileName = string.IsNullOrWhiteSpace(title) ? id : string.Concat(title.Trim().Split(Path.GetInvalidFileNameChars()));
        return new ResolvedLink("Clyp", direct, fileName + ".mp3", []);
    }

    private static async Task<ResolvedLink?> FreeTransferAsync(Uri link, CancellationToken token)
    {
        // A transfer lists its files; each file's download address comes from a second API call (FreeFrFolder plugin).
        var key = FreeTransfer.Match(link.AbsolutePath).Groups[1].Value;
        using var document = await GetJsonAsync($"https://api.scw.iliad.fr/freetransfert/v2/transfers/{key}", token).ConfigureAwait(false);
        if (document is null || !document.RootElement.TryGetProperty("files", out var files) || files.ValueKind != JsonValueKind.Array) return null;
        var found = new List<Uri>();
        foreach (var file in files.EnumerateArray().Take(200))
        {
            if (!file.TryGetProperty("path", out var path) || path.GetString() is not { Length: > 0 } name) continue;
            using var answer = await GetJsonAsync($"https://api.scw.iliad.fr/freetransfert/v2/files?transferKey={Uri.EscapeDataString(key)}&path={Uri.EscapeDataString(name)}", token).ConfigureAwait(false);
            if (answer?.RootElement.TryGetProperty("url", out var url) == true && Uri.TryCreate(url.GetString(), UriKind.Absolute, out var direct)) found.Add(direct);
        }
        return found.Count == 0 ? null : new ResolvedLink("Free transfert", null, null, found);
    }

    private static async Task<JsonDocument?> GetJsonAsync(string address, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.Accept.ParseAdd("application/json");
        using var response = await Client.SendAsync(request, token).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) return null;
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(token).ConfigureAwait(false));
    }

    private static string EscapePath(string path) => string.Join('/', path.Split('/').Select(Uri.EscapeDataString));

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

    private static async Task<ResolvedLink?> SendspaceAsync(Uri link, CancellationToken token)
    {
        // The public file page carries the download button, or at least the fsNNnNN.sendspace.com/dl/ address.
        var html = await Client.GetStringAsync(link, token).ConfigureAwait(false);
        var match = SendspaceButton.Match(html);
        if (!match.Success) match = SendspaceDirect.Match(html);
        if (!match.Success) return null;
        var direct = new Uri(WebUtility.HtmlDecode(match.Groups[1].Value));
        return new ResolvedLink("Sendspace", direct, Uri.UnescapeDataString(Path.GetFileName(direct.AbsolutePath)), []);
    }

    private static async Task<ResolvedLink?> StreamableAsync(Uri link, CancellationToken token)
    {
        // The public video API lists the MP4 rendition, the file JDownloader's StreamableCom downloads.
        var id = StreamableVideo.Match(link.AbsolutePath).Groups[1].Value;
        using var response = await Client.GetAsync($"https://api.streamable.com/videos/{id}", token).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) return null;
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token).ConfigureAwait(false));
        var root = document.RootElement;
        if (!root.TryGetProperty("files", out var files)) return null;
        JsonElement best = default;
        foreach (var name in new[] { "mp4", "mp4-high", "mp4-mobile" })
            if (files.TryGetProperty(name, out var file) && file.TryGetProperty("url", out var url) && url.ValueKind == JsonValueKind.String)
            {
                best = url;
                break;
            }
        if (best.ValueKind != JsonValueKind.String) return null;
        var address = best.GetString()!;
        if (address.StartsWith("//", StringComparison.Ordinal)) address = "https:" + address;
        var title = root.TryGetProperty("title", out var titleValue) && titleValue.ValueKind == JsonValueKind.String && titleValue.GetString() is { Length: > 0 } text
            ? text
            : id;
        return new ResolvedLink("Streamable", new Uri(address), SafeName(title) + ".mp4", []);
    }

    private static async Task<ResolvedLink?> ImgurAsync(Uri link, CancellationToken token)
    {
        var match = ImgurImage.Match(link.AbsolutePath);
        var id = match.Groups[1].Value;
        if (link.Host == "i.imgur.com" && Path.HasExtension(link.AbsolutePath))
        {
            // A direct image link; a .gifv is a web page around an MP4, so the MP4 is taken instead.
            var extension = Path.GetExtension(link.AbsolutePath).ToLowerInvariant();
            if (extension == ".gifv") extension = ".mp4";
            return new ResolvedLink("Imgur", new Uri($"https://i.imgur.com/{id}{extension}"), id + extension, []);
        }
        var html = await Client.GetStringAsync($"https://imgur.com/{id}", token).ConfigureAwait(false);
        var found = OgVideo.Match(html);
        if (!found.Success) found = OgImage.Match(html);
        if (!found.Success) return null;
        var direct = new Uri(WebUtility.HtmlDecode(found.Groups[1].Value).Split('?')[0]);
        return new ResolvedLink("Imgur", direct, Path.GetFileName(direct.AbsolutePath), []);
    }

    private static ResolvedLink Giphy(Uri link)
    {
        // Every GIF page and media address maps to the original GIF by its id, as JDownloader's GiphyCom rewrites them.
        var match = GiphyPage.Match(link.AbsolutePath);
        var id = match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
        return new ResolvedLink("Giphy", new Uri($"https://i.giphy.com/media/{id}/giphy.gif"), id + ".gif", []);
    }

    private static async Task<ResolvedLink?> ImgbbAsync(Uri link, CancellationToken token)
    {
        // The image page's download button carries the original file.
        var html = await Client.GetStringAsync(link, token).ConfigureAwait(false);
        var found = ImgbbDownload.Match(html);
        if (!found.Success) found = OgImage.Match(html);
        if (!found.Success) return null;
        var direct = new Uri(WebUtility.HtmlDecode(found.Groups[1].Value));
        return new ResolvedLink("ImgBB", direct, Uri.UnescapeDataString(Path.GetFileName(direct.AbsolutePath)), []);
    }

    private static async Task<ResolvedLink?> SoundgasmAsync(Uri link, CancellationToken token)
    {
        var html = await Client.GetStringAsync(link, token).ConfigureAwait(false);
        var media = SoundgasmMedia.Match(html);
        if (!media.Success) return null;
        var direct = new Uri(media.Groups[1].Value);
        var title = SoundgasmTitle.Match(html);
        var name = title.Success && title.Groups[1].Value.Length > 0
            ? SafeName(WebUtility.HtmlDecode(title.Groups[1].Value)) + Path.GetExtension(direct.AbsolutePath)
            : Path.GetFileName(direct.AbsolutePath);
        return new ResolvedLink("Soundgasm", direct, name, []);
    }

    private static async Task<ResolvedLink?> YandexDiskAsync(Uri link, CancellationToken token)
    {
        // Public resources: the metadata API gives the name and type, the download API a temporary address.
        // A public folder downloads as one ZIP archive, as Yandex Disk offers it.
        var key = Uri.EscapeDataString(link.GetLeftPart(UriPartial.Path));
        using var meta = await Client.GetAsync($"https://cloud-api.yandex.net/v1/disk/public/resources?public_key={key}&limit=0", token).ConfigureAwait(false);
        if (!meta.IsSuccessStatusCode) return null;
        using var info = JsonDocument.Parse(await meta.Content.ReadAsStringAsync(token).ConfigureAwait(false));
        var name = info.RootElement.TryGetProperty("name", out var nameValue) ? nameValue.GetString() ?? "yandex-disk" : "yandex-disk";
        var folder = info.RootElement.TryGetProperty("type", out var type) && type.GetString() == "dir";
        using var response = await Client.GetAsync($"https://cloud-api.yandex.net/v1/disk/public/resources/download?public_key={key}", token).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) return null;
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token).ConfigureAwait(false));
        if (!document.RootElement.TryGetProperty("href", out var href) || href.GetString() is not { Length: > 0 } address) return null;
        return new ResolvedLink("Yandex Disk", new Uri(address), SafeName(name) + (folder ? ".zip" : string.Empty), []);
    }

    private static async Task<ResolvedLink?> RedgifsAsync(Uri link, CancellationToken token)
    {
        // The API needs a temporary guest token; the video file itself downloads without one.
        var id = RedgifsWatch.Match(link.AbsolutePath).Groups[1].Value.ToLowerInvariant();
        using var tokenRequest = new HttpRequestMessage(HttpMethod.Get, "https://api.redgifs.com/v2/auth/temporary");
        tokenRequest.Headers.Referrer = new Uri("https://www.redgifs.com/");
        tokenRequest.Headers.TryAddWithoutValidation("Origin", "https://www.redgifs.com");
        using var tokenResponse = await Client.SendAsync(tokenRequest, token).ConfigureAwait(false);
        if (!tokenResponse.IsSuccessStatusCode) return null;
        using var tokenJson = JsonDocument.Parse(await tokenResponse.Content.ReadAsStringAsync(token).ConfigureAwait(false));
        if (!tokenJson.RootElement.TryGetProperty("token", out var guest) || guest.GetString() is not { Length: > 0 } bearer) return null;
        using var request = new HttpRequestMessage(HttpMethod.Get, $"https://api.redgifs.com/v2/gifs/{id}");
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", bearer);
        request.Headers.Referrer = new Uri("https://www.redgifs.com/");
        request.Headers.TryAddWithoutValidation("Origin", "https://www.redgifs.com");
        using var response = await Client.SendAsync(request, token).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) return null;
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token).ConfigureAwait(false));
        if (!document.RootElement.TryGetProperty("gif", out var gif) || !gif.TryGetProperty("urls", out var urls)) return null;
        foreach (var quality in new[] { "hd", "sd" })
            if (urls.TryGetProperty(quality, out var url) && url.GetString() is { Length: > 0 } address)
                return new ResolvedLink("RedGIFs", new Uri(address), id + Path.GetExtension(new Uri(address).AbsolutePath), []);
        return null;
    }

    private static async Task<ResolvedLink?> VidyardAsync(Uri link, CancellationToken token)
    {
        // The player description lists MP4 renditions by profile; the best one is taken, as JDownloader's VidyardCom does.
        var id = VidyardWatch.Match(link.AbsolutePath).Groups[1].Value;
        using var response = await Client.GetAsync($"https://play.vidyard.com/player/{id}.json", token).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) return null;
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token).ConfigureAwait(false));
        if (!document.RootElement.TryGetProperty("payload", out var payload)) return null;
        string? title = null;
        JsonElement files = default;
        if (payload.TryGetProperty("chapters", out var chapters) && chapters.ValueKind == JsonValueKind.Array && chapters.GetArrayLength() > 0)
        {
            var chapter = chapters[0];
            title = chapter.TryGetProperty("name", out var name) ? name.GetString() : null;
            if (chapter.TryGetProperty("sources", out var sources) && sources.TryGetProperty("mp4", out var mp4)) files = mp4;
        }
        if (files.ValueKind != JsonValueKind.Array) return null;
        foreach (var quality in new[] { "full_hd", "hd", "720p", "480p", "360p", "sd" })
            foreach (var file in files.EnumerateArray())
            {
                if (!file.TryGetProperty("profile", out var profile) || profile.GetString() != quality) continue;
                var address = file.TryGetProperty("url", out var url) ? url.GetString() : null;
                if (string.IsNullOrEmpty(address) && file.TryGetProperty("unsecure_url", out var plain)) address = plain.GetString();
                if (string.IsNullOrEmpty(address)) continue;
                return new ResolvedLink("Vidyard", new Uri(address), SafeName(string.IsNullOrWhiteSpace(title) ? id : title) + ".mp4", []);
            }
        return null;
    }

    private static async Task<ResolvedLink?> SwissTransferAsync(Uri link, CancellationToken token)
    {
        // The link API names the download host and the files; each file downloads from that host, as in SwisstransferComFolder.
        var uuid = SwissTransferLink.Match(link.AbsolutePath).Groups[1].Value;
        using var response = await Client.GetAsync($"https://www.swisstransfer.com/api/links/{uuid}", token).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) return null;
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token).ConfigureAwait(false));
        if (!document.RootElement.TryGetProperty("data", out var data)) return null;
        if (data.TryGetProperty("type", out var type) && type.GetString() is "need_password" or "wrong_password" or "expired") return null;
        if (!data.TryGetProperty("downloadHost", out var hostValue) || hostValue.GetString() is not { Length: > 0 } downloadHost) return null;
        if (!data.TryGetProperty("container", out var container) || !container.TryGetProperty("files", out var files) || files.ValueKind != JsonValueKind.Array) return null;
        var links = new List<Uri>();
        foreach (var file in files.EnumerateArray())
            if (file.TryGetProperty("UUID", out var id) && id.GetString() is { Length: > 0 } fileId)
                links.Add(new Uri($"https://{downloadHost}/api/download/{uuid}/{fileId}"));
        if (links.Count == 0) return null;
        if (links.Count == 1)
        {
            var name = files[0].TryGetProperty("fileName", out var fileName) ? fileName.GetString() : null;
            return new ResolvedLink("SwissTransfer", links[0], name is null ? null : SafeName(name), []);
        }
        return new ResolvedLink("SwissTransfer", null, null, links);
    }

    private static async Task<ResolvedLink?> FilemailAsync(Uri link, CancellationToken token)
    {
        // One file downloads directly; a transfer with several files downloads as the ZIP Filemail builds, as FilemailCom does.
        var id = FilemailTransfer.Match(link.AbsolutePath).Groups[1].Value;
        using var request = new HttpRequestMessage(HttpMethod.Get, $"https://www.filemail.com/api/transfer/get?filesLimit=100&skipreg=false&transferid={id}");
        request.Headers.Accept.ParseAdd("application/json");
        using var response = await Client.SendAsync(request, token).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) return null;
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(token).ConfigureAwait(false));
        if (!document.RootElement.TryGetProperty("transfer", out var transfer)) return null;
        if (transfer.TryGetProperty("isexpired", out var expired) && expired.ValueKind == JsonValueKind.True) return null;
        if (transfer.TryGetProperty("files", out var files) && files.ValueKind == JsonValueKind.Array && files.GetArrayLength() == 1)
        {
            var file = files[0];
            if (file.TryGetProperty("downloadurl", out var url) && url.GetString() is { Length: > 0 } address)
                return new ResolvedLink("Filemail", new Uri(address), file.TryGetProperty("filename", out var name) ? name.GetString() : null, []);
        }
        if (transfer.TryGetProperty("compressedfileurl", out var zip) && zip.GetString() is { Length: > 0 } zipAddress)
            return new ResolvedLink("Filemail", new Uri(zipAddress), id + ".zip", []);
        return null;
    }

    private static string SafeName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim();
        return cleaned.Length > 150 ? cleaned[..150] : cleaned;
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
