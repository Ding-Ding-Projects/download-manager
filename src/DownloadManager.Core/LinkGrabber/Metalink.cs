using System.Xml;
using System.Xml.Linq;

namespace DownloadManager.Core.LinkGrabber;

/// <summary>One file listed in a Metalink: its name, size, mirrors (best first) and the strongest hash given.</summary>
public sealed record MetalinkFile(string Name, long? Size, IReadOnlyList<Uri> Mirrors, string? ExpectedHash);

/// <summary>
/// Reads Metalink 4 (.meta4, RFC 5854) and Metalink 3 (.metalink) files: a list of files, each with
/// mirror addresses and hashes. Written for this app from the public format; it reads no remote content.
/// </summary>
public static class MetalinkReader
{
    /// <summary>Hash names in the order they are preferred, with the name the checksum verifier uses.</summary>
    private static readonly (string Name, string Algorithm)[] HashPreference =
    [
        ("sha-256", "SHA-256"), ("sha256", "SHA-256"), ("sha-1", "SHA-1"), ("sha1", "SHA-1"), ("md5", "MD5")
    ];

    public static IReadOnlyList<MetalinkFile> Read(string content)
    {
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 32 * 1024 * 1024 };
        using var text = new StringReader(content);
        using var reader = XmlReader.Create(text, settings);
        var document = XDocument.Load(reader);
        var files = new List<MetalinkFile>();
        foreach (var file in document.Descendants().Where(element => element.Name.LocalName == "file"))
        {
            var name = Path.GetFileName((string?)file.Attribute("name") ?? string.Empty);
            if (string.IsNullOrWhiteSpace(name)) continue;
            long? size = long.TryParse(Child(file, "size")?.Value.Trim(), out var bytes) && bytes >= 0 ? bytes : null;

            // Metalink 4 puts <url priority="1"> under <file>; Metalink 3 puts <url preference="100"> under <resources>.
            var mirrors = file.Descendants()
                .Where(element => element.Name.LocalName == "url")
                .Select(element => (Address: element.Value.Trim(), Rank: Rank(element)))
                .Where(entry => Uri.TryCreate(entry.Address, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" or "ftp")
                .OrderBy(entry => entry.Rank)
                .Select(entry => new Uri(entry.Address))
                .DistinctBy(uri => uri.AbsoluteUri)
                .ToList();
            if (mirrors.Count == 0) continue;

            string? expected = null;
            var hashes = file.Descendants().Where(element => element.Name.LocalName == "hash" && element.Parent?.Name.LocalName != "pieces").ToList();
            foreach (var (hashName, algorithm) in HashPreference)
            {
                var match = hashes.FirstOrDefault(element => string.Equals((string?)element.Attribute("type"), hashName, StringComparison.OrdinalIgnoreCase));
                if (match is not null && IsHex(match.Value.Trim()))
                {
                    expected = $"{algorithm}:{match.Value.Trim().ToLowerInvariant()}";
                    break;
                }
            }
            files.Add(new MetalinkFile(name, size, mirrors, expected));
        }
        return files;
    }

    private static XElement? Child(XElement parent, string name) => parent.Elements().FirstOrDefault(element => element.Name.LocalName == name);

    /// <summary>Lower ranks come first: Metalink 4 priority counts up, Metalink 3 preference counts down.</summary>
    private static int Rank(XElement url)
    {
        if (int.TryParse((string?)url.Attribute("priority"), out var priority)) return priority;
        if (int.TryParse((string?)url.Attribute("preference"), out var preference)) return 1000 - preference;
        return 500;
    }

    private static bool IsHex(string value) => value.Length is >= 32 and <= 128 && value.All(Uri.IsHexDigit);
}
