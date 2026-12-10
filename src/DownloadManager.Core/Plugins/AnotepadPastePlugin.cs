/*
 * Ported from the Anotepad hoster and crawler behavior in the pinned JDownloader SVN source.
 * The original Java files carry a GNU GPL v3 or later notice and remain preserved under
 * vendor/jdownloader/JDownloader/src/jd/plugins/hoster/ and /decrypter/.
 */
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using DownloadManager.Core.Downloads;

namespace DownloadManager.Core.Plugins;

public sealed class AnotepadPastePlugin : IDownloadSourcePlugin
{
    private const int MaximumPageBytes = 2 * 1024 * 1024;
    private static readonly Regex NotePath = new("^/notes/(?<id>[a-z0-9]+)/?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex PlainTextBlock = new(
        "<div\\s+class\\s*=\\s*\"plaintext[^\"]*\"[^>]*>(?<text>.*?)</div>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant);
    private static readonly Regex RichTextBlock = new(
        "<div\\s+class\\s*=\\s*\"richtext[^\"]*\"[^>]*>(?<text>.*?)</div>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant);
    private static readonly Regex Anchor = new(
        "<a\\b[^>]*\\bhref\\s*=\\s*(?<quote>[\"'])(?<url>https?://.*?)(?:\\k<quote>)[^>]*>(?<text>.*?)</a>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant);
    private static readonly Regex LineBreaks = new("<br\\s*/?>|</(div|p|li|h[1-6])\\s*>",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex Tags = new("<[^>]+>", RegexOptions.Singleline | RegexOptions.CultureInvariant);

    public string Id => "anotepad-public-note";

    public bool CanHandle(Uri source) =>
        (source.Scheme is "http" or "https") &&
        (source.Host.Equals("anotepad.com", StringComparison.OrdinalIgnoreCase) ||
         source.Host.Equals("www.anotepad.com", StringComparison.OrdinalIgnoreCase)) &&
        NotePath.IsMatch(source.AbsolutePath);

    public string? GetSuggestedFileName(Uri source)
    {
        var match = NotePath.Match(source.AbsolutePath);
        return match.Success ? $"{match.Groups["id"].Value}.txt" : null;
    }

    public async Task<HttpResponseMessage?> TryCreateResponseAsync(HttpClient client, DownloadItem item,
        CancellationToken cancellationToken)
    {
        if (!CanHandle(item.Source)) return null;

        using var request = new HttpRequestMessage(HttpMethod.Get, item.Source);
        if (Uri.TryCreate(item.Request.Referrer, UriKind.Absolute, out var referrer))
            request.Headers.Referrer = referrer;

        var page = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        if (!page.IsSuccessStatusCode) return page;

        string html;
        try
        {
            html = await ReadPageAsync(page, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            page.Dispose();
        }

        if (html.Contains("This note either is private or has been deleted", StringComparison.OrdinalIgnoreCase))
            return new HttpResponseMessage(HttpStatusCode.NotFound);

        var text = ExtractText(html);
        if (text is null)
            return new HttpResponseMessage(HttpStatusCode.BadGateway)
            {
                Content = new StringContent("The note page did not contain readable text.", Encoding.UTF8, "text/plain")
            };

        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(text, Encoding.UTF8, "text/plain")
        };
    }

    private static async Task<string> ReadPageAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.Content.Headers.ContentLength is > MaximumPageBytes)
            throw new InvalidDataException("The note page exceeds the 2 MiB parsing limit.");

        await using var input = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var output = new MemoryStream();
        var buffer = new byte[16 * 1024];
        while (true)
        {
            var read = await input.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
            if (read == 0) break;
            if (output.Length + read > MaximumPageBytes)
                throw new InvalidDataException("The note page exceeds the 2 MiB parsing limit.");
            output.Write(buffer, 0, read);
        }

        var charset = response.Content.Headers.ContentType?.CharSet?.Trim('"');
        try
        {
            return Encoding.GetEncoding(charset ?? "utf-8").GetString(output.ToArray());
        }
        catch (ArgumentException)
        {
            return Encoding.UTF8.GetString(output.ToArray());
        }
    }

    private static string? ExtractText(string html)
    {
        var match = PlainTextBlock.Match(html);
        if (!match.Success) match = RichTextBlock.Match(html);
        if (!match.Success) return null;

        var withLinks = Anchor.Replace(match.Groups["text"].Value, "$3 ($2)");
        var lineBreaks = LineBreaks.Replace(withLinks, Environment.NewLine);
        var plain = WebUtility.HtmlDecode(Tags.Replace(lineBreaks, string.Empty)).Trim();
        return plain.Length == 0 ? null : plain;
    }
}
