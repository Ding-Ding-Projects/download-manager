/*
 * Ported from the generic paste hoster and crawler behavior in the pinned JDownloader SVN source.
 * The original Java files carry a GNU GPL v3 or later notice and remain preserved under
 * vendor/jdownloader/JDownloader/src/jd/plugins/hoster/ and /decrypter/.
 */
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using DownloadManager.Core.Downloads;

namespace DownloadManager.Core.Plugins;

public abstract class PublicPasteHosterPlugin : IDownloadSourcePlugin
{
    private const int MaximumPageBytes = 2 * 1024 * 1024;
    private static readonly Regex Anchor = new(
        @"<a\b[^>]*\bhref\s*=\s*(?<quote>[""'])(?<url>https?://.*?)(?:\k<quote>)[^>]*>(?<text>.*?)</a>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant);
    private static readonly Regex LineBreaks = new("<br\\s*/?>|</(div|p|li|h[1-6])\\s*>",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex Tags = new("<[^>]+>", RegexOptions.Singleline | RegexOptions.CultureInvariant);

    public abstract string Id { get; }
    public abstract bool CanHandle(Uri source);
    public abstract string? GetSuggestedFileName(Uri source);
    protected abstract string? ExtractText(string html);
    protected virtual bool IsUnavailable(string html) => false;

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

        if (IsUnavailable(html)) return new HttpResponseMessage(HttpStatusCode.NotFound);
        var text = ExtractText(html);
        if (text is null)
            return new HttpResponseMessage(HttpStatusCode.BadGateway)
            {
                Content = new StringContent("The public note page did not contain readable text.", Encoding.UTF8, "text/plain")
            };

        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(text, Encoding.UTF8, "text/plain")
        };
    }

    protected static string? HtmlToText(string html)
    {
        var withLinks = Anchor.Replace(html, match =>
        {
            var label = Tags.Replace(match.Groups["text"].Value, string.Empty);
            var url = WebUtility.HtmlDecode(match.Groups["url"].Value);
            return $"{label} ({url})";
        });
        var lineBreaks = LineBreaks.Replace(withLinks, Environment.NewLine);
        var plain = WebUtility.HtmlDecode(Tags.Replace(lineBreaks, string.Empty)).Trim();
        return plain.Length == 0 ? null : plain;
    }

    private static async Task<string> ReadPageAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.Content.Headers.ContentLength is > MaximumPageBytes)
            throw new InvalidDataException("The public note page exceeds the 2 MiB parsing limit.");

        await using var input = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var output = new MemoryStream();
        var buffer = new byte[16 * 1024];
        while (true)
        {
            var read = await input.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
            if (read == 0) break;
            if (output.Length + read > MaximumPageBytes)
                throw new InvalidDataException("The public note page exceeds the 2 MiB parsing limit.");
            output.Write(buffer, 0, read);
        }

        var charset = response.Content.Headers.ContentType?.CharSet?.Trim('"');
        try
        {
            return Encoding.GetEncoding(charset ?? "utf-8").GetString(output.ToArray());
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException)
        {
            return Encoding.UTF8.GetString(output.ToArray());
        }
    }
}
