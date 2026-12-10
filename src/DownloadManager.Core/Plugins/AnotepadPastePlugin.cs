/*
 * Ported from AnotepadCom and AnotepadComCrawler in the pinned JDownloader SVN source.
 * The original Java files carry a GNU GPL v3 or later notice and remain preserved under
 * vendor/jdownloader/JDownloader/src/jd/plugins/hoster/ and /decrypter/.
 */
using System.Text.RegularExpressions;

namespace DownloadManager.Core.Plugins;

public sealed class AnotepadPastePlugin : PublicPasteHosterPlugin
{
    private static readonly Regex NotePath = new("^/notes/(?<id>[a-z0-9]+)/?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex PlainTextBlock = new(
        "<div\\s+class\\s*=\\s*\"plaintext[^\"]*\"[^>]*>(?<text>.*?)</div>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant);
    private static readonly Regex RichTextBlock = new(
        "<div\\s+class\\s*=\\s*\"richtext[^\"]*\"[^>]*>(?<text>.*?)</div>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant);

    public override string Id => "anotepad-public-note";

    public override bool CanHandle(Uri source) =>
        (source.Scheme is "http" or "https") &&
        (source.Host.Equals("anotepad.com", StringComparison.OrdinalIgnoreCase) ||
         source.Host.Equals("www.anotepad.com", StringComparison.OrdinalIgnoreCase)) &&
        NotePath.IsMatch(source.AbsolutePath);

    public override string? GetSuggestedFileName(Uri source)
    {
        var match = NotePath.Match(source.AbsolutePath);
        return match.Success ? $"{match.Groups["id"].Value}.txt" : null;
    }

    protected override bool IsUnavailable(string html) =>
        html.Contains("This note either is private or has been deleted", StringComparison.OrdinalIgnoreCase);

    protected override string? ExtractText(string html)
    {
        var match = PlainTextBlock.Match(html);
        if (!match.Success) match = RichTextBlock.Match(html);
        return match.Success ? HtmlToText(match.Groups["text"].Value) : null;
    }
}
