/*
 * Ported from Paste2Org and Paste2OrgCrawler in the pinned JDownloader SVN source.
 * The original Java files carry a GNU GPL v3 or later notice and remain preserved under
 * vendor/jdownloader/JDownloader/src/jd/plugins/hoster/ and /decrypter/.
 */
using System.Net;
using System.Text.RegularExpressions;

namespace DownloadManager.Core.Plugins;

public sealed class Paste2OrgPastePlugin : PublicPasteHosterPlugin
{
    private static readonly Regex PastePath = new("^/(?<id>[A-Za-z0-9]+)/?$", RegexOptions.CultureInvariant);
    private static readonly Regex HighlightBlock = new(
        "<ol\\s+class\\s*=\\s*[\"'][^\"']*highlight\\s+code[^\"']*[\"'][^>]*>(?<text>.*?)</ol>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant);
    private static readonly Regex LineText = new(
        "id=[\"']line-\\d+[\"']>\\s*<div>(?<text>[^<]+)</div>",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public override string Id => "paste2-org-public-text";

    public override bool CanHandle(Uri source) =>
        (source.Scheme is "http" or "https") &&
        (source.Host.Equals("paste2.org", StringComparison.OrdinalIgnoreCase) ||
         source.Host.Equals("www.paste2.org", StringComparison.OrdinalIgnoreCase)) &&
        PastePath.IsMatch(source.AbsolutePath);

    public override string? GetSuggestedFileName(Uri source)
    {
        var match = PastePath.Match(source.AbsolutePath);
        return match.Success ? $"paste2-{match.Groups["id"].Value}.txt" : null;
    }

    protected override string? ExtractText(string html)
    {
        var match = HighlightBlock.Match(html);
        if (!match.Success) return null;

        var lines = LineText.Matches(match.Groups["text"].Value)
            .Select(line => WebUtility.HtmlDecode(line.Groups["text"].Value))
            .ToArray();
        return lines.Length > 0 ? string.Join(Environment.NewLine, lines) : HtmlToText(match.Groups["text"].Value);
    }
}
