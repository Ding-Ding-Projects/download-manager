using System.Net;
using System.Text;
using System.Text.Json;

namespace DownloadManager.Core.LinkGrabber;

/// <summary>The file formats the link file studio can write.</summary>
public enum LinkFileFormat
{
    /// <summary>A .crawljob file holding a JSON array of jobs.</summary>
    CrawlJobJson,
    /// <summary>A .crawljob file in the key=value form, one block per job.</summary>
    CrawlJobProperties,
    /// <summary>A plain .txt file with one link per line.</summary>
    LinkList,
    /// <summary>An .html page that lists every link, grouped by package.</summary>
    HtmlPage,
    /// <summary>An Internet shortcut (.url) for the first link.</summary>
    Shortcut
}

/// <summary>
/// Writes jobs as JDownloader-compatible .crawljob files and as plain link files.
/// Everything written here is read back by <see cref="CrawlJobParser"/> and the LinkGrabber's link file loader.
/// </summary>
public static class LinkFileWriter
{
    public static string Extension(LinkFileFormat format) => format switch
    {
        LinkFileFormat.CrawlJobJson or LinkFileFormat.CrawlJobProperties => ".crawljob",
        LinkFileFormat.LinkList => ".txt",
        LinkFileFormat.HtmlPage => ".html",
        _ => ".url"
    };

    public static string Write(IReadOnlyList<CrawlJob> jobs, LinkFileFormat format) => format switch
    {
        LinkFileFormat.CrawlJobJson => WriteJson(jobs),
        LinkFileFormat.CrawlJobProperties => WriteProperties(jobs),
        LinkFileFormat.LinkList => WriteLinkList(jobs),
        LinkFileFormat.HtmlPage => WriteHtml(jobs),
        _ => WriteShortcut(jobs)
    };

    /// <summary>The links in a job's text, one per line; text without a recognised link is kept as written.</summary>
    public static IReadOnlyList<string> Links(CrawlJob job)
    {
        var found = LinkCrawler.ExtractLinks(job.Text).Select(uri => uri.AbsoluteUri).ToList();
        return found.Count > 0 ? found : job.Text.Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0).ToList();
    }

    public static string WriteJson(IReadOnlyList<CrawlJob> jobs)
    {
        var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer, new JsonWriterOptions { Indented = true }))
        {
            json.WriteStartArray();
            foreach (var job in jobs)
            {
                json.WriteStartObject();
                json.WriteString("text", string.Join("\n", Links(job)));
                WriteOptional(json, "packageName", job.PackageName);
                WriteOptional(json, "downloadFolder", job.DownloadFolder);
                WriteOptional(json, "filename", job.FileName);
                WriteOptional(json, "comment", job.Comment);
                json.WriteString("enabled", Flag(job.Enabled));
                json.WriteString("autoStart", Flag(job.AutoStart));
                json.WriteString("autoConfirm", Flag(job.AutoConfirm));
                if (job.DeepAnalyse is { } deep) json.WriteBoolean("deepAnalyseEnabled", deep);
                if (job.ExtractPasswords.Count > 0)
                {
                    json.WriteStartArray("extractPasswords");
                    foreach (var password in job.ExtractPasswords) json.WriteStringValue(password);
                    json.WriteEndArray();
                }
                json.WriteEndObject();
            }
            json.WriteEndArray();
        }
        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    /// <summary>
    /// The key=value form. Each job is one block that begins with text=, so a reader starts a new job at each block.
    /// Several links share one text= line, separated by spaces, because every later line would be read as a new key.
    /// </summary>
    public static string WriteProperties(IReadOnlyList<CrawlJob> jobs)
    {
        var text = new StringBuilder();
        text.AppendLine("# Written by Download Manager's link file studio");
        foreach (var job in jobs)
        {
            text.AppendLine();
            text.Append("text=").AppendLine(string.Join(" ", Links(job)));
            AppendOptional(text, "packageName", job.PackageName);
            AppendOptional(text, "downloadFolder", job.DownloadFolder);
            AppendOptional(text, "filename", job.FileName);
            AppendOptional(text, "comment", job.Comment);
            text.Append("enabled=").AppendLine(Flag(job.Enabled));
            text.Append("autoStart=").AppendLine(Flag(job.AutoStart));
            text.Append("autoConfirm=").AppendLine(Flag(job.AutoConfirm));
            if (job.DeepAnalyse is { } deep) text.Append("deepAnalyseEnabled=").AppendLine(deep ? "true" : "false");
            if (job.ExtractPasswords.Count > 0)
                text.Append("extractPasswords=").AppendLine(JsonSerializer.Serialize(job.ExtractPasswords));
        }
        return text.ToString();
    }

    public static string WriteLinkList(IReadOnlyList<CrawlJob> jobs)
    {
        var text = new StringBuilder();
        foreach (var job in jobs)
        {
            if (jobs.Count > 1 && !string.IsNullOrWhiteSpace(job.PackageName)) text.Append("# ").AppendLine(OneLine(job.PackageName));
            foreach (var link in Links(job)) text.AppendLine(link);
        }
        return text.ToString();
    }

    public static string WriteHtml(IReadOnlyList<CrawlJob> jobs)
    {
        var html = new StringBuilder();
        html.AppendLine("<!DOCTYPE html>");
        html.AppendLine("<html lang=\"en\"><head><meta charset=\"utf-8\"><title>Links</title>");
        html.AppendLine("<style>body{font-family:system-ui,sans-serif;max-width:860px;margin:40px auto;padding:0 20px;line-height:1.5}a{word-break:break-all}</style>");
        html.AppendLine("</head><body>");
        foreach (var job in jobs)
        {
            html.Append("<h2>").Append(WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(job.PackageName) ? "Links" : job.PackageName)).AppendLine("</h2>");
            if (!string.IsNullOrWhiteSpace(job.Comment)) html.Append("<p>").Append(WebUtility.HtmlEncode(job.Comment)).AppendLine("</p>");
            html.AppendLine("<ul>");
            foreach (var link in Links(job))
            {
                var encoded = WebUtility.HtmlEncode(link);
                html.Append("<li><a href=\"").Append(encoded).Append("\">").Append(encoded).AppendLine("</a></li>");
            }
            html.AppendLine("</ul>");
        }
        html.AppendLine("</body></html>");
        return html.ToString();
    }

    /// <summary>An Internet shortcut holds one address, so only the first link is written.</summary>
    public static string WriteShortcut(IReadOnlyList<CrawlJob> jobs)
    {
        var first = jobs.SelectMany(Links).FirstOrDefault() ?? string.Empty;
        return "[InternetShortcut]\r\nURL=" + OneLine(first) + "\r\n";
    }

    private static string Flag(bool value) => value ? "TRUE" : "FALSE";

    private static string OneLine(string value) => value.Replace('\r', ' ').Replace('\n', ' ').Trim();

    private static void WriteOptional(Utf8JsonWriter json, string key, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value)) json.WriteString(key, value.Trim());
    }

    private static void AppendOptional(StringBuilder text, string key, string? value)
    {
        // The parser reads two backslashes as one.
        if (!string.IsNullOrWhiteSpace(value)) text.Append(key).Append('=').AppendLine(OneLine(value).Replace(@"\", @"\\"));
    }
}
