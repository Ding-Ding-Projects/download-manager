using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace DownloadManager.Core.Downloads;

public sealed record ChecksumResult(bool Matches, string Algorithm, string Source, string Message);

/// <summary>
/// Verifies a finished file against checksum files beside it, as JDownloader does with SFV and hash files:
/// <c>.sfv</c> (CRC32), <c>.md5</c>, <c>.sha1</c> and <c>.sha256</c>, either named after the file or listing it.
/// </summary>
public static class ChecksumVerifier
{
    private static readonly Regex HashLine = new(@"^(?<hash>[0-9a-fA-F]{8,128})\s+\*?(?<name>.+)$", RegexOptions.CultureInvariant);
    private static readonly Regex BsdLine = new(@"^(?<alg>MD5|SHA1|SHA256)\s*\((?<name>.+)\)\s*=\s*(?<hash>[0-9a-fA-F]+)$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    private static readonly Regex SfvLine = new(@"^(?<name>.+?)\s+(?<hash>[0-9a-fA-F]{8})$", RegexOptions.CultureInvariant);

    /// <summary>
    /// Returns null when nothing gives a checksum for this file. A hash that came with the link, such as from a
    /// Metalink, as "SHA-256:hex", "SHA-1:hex" or "MD5:hex", is used before checksum files beside the file.
    /// </summary>
    public static async Task<ChecksumResult?> VerifyAsync(string path, CancellationToken token, string? linkHash = null)
    {
        var fromLink = ParseLinkHash(linkHash);
        if ((fromLink ?? FindExpected(path)) is not { } expected) return null;
        string actual;
        await using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, FileOptions.Asynchronous | FileOptions.SequentialScan))
        {
            actual = expected.Algorithm switch
            {
                "CRC32" => (await Crc32.ComputeAsync(stream, token).ConfigureAwait(false)).ToString("x8"),
                "MD5" => Convert.ToHexString(await MD5.HashDataAsync(stream, token).ConfigureAwait(false)),
                "SHA-1" => Convert.ToHexString(await SHA1.HashDataAsync(stream, token).ConfigureAwait(false)),
                _ => Convert.ToHexString(await SHA256.HashDataAsync(stream, token).ConfigureAwait(false))
            };
        }
        var matches = string.Equals(actual, expected.Hash, StringComparison.OrdinalIgnoreCase);
        return new ChecksumResult(matches, expected.Algorithm, expected.Source, matches
            ? $"{expected.Algorithm} matches {expected.Source}"
            : $"{expected.Algorithm} does not match {expected.Source}. The file may be damaged; download it again.");
    }

    private static (string Algorithm, string Hash, string Source)? ParseLinkHash(string? linkHash)
    {
        if (string.IsNullOrWhiteSpace(linkHash)) return null;
        var colon = linkHash.IndexOf(':');
        if (colon <= 0) return null;
        var algorithm = linkHash[..colon].Trim().ToUpperInvariant();
        var hash = linkHash[(colon + 1)..].Trim();
        if (algorithm is not ("SHA-256" or "SHA-1" or "MD5") || hash.Length < 32 || !hash.All(Uri.IsHexDigit)) return null;
        return (algorithm, hash, "the link's checksum");
    }

    private static (string Algorithm, string Hash, string Source)? FindExpected(string path)
    {
        var folder = Path.GetDirectoryName(path);
        var name = Path.GetFileName(path);
        if (folder is null || !Directory.Exists(folder)) return null;
        var candidates = new (string Extension, string Algorithm)[] { (".sha256", "SHA-256"), (".sha1", "SHA-1"), (".md5", "MD5"), (".sfv", "CRC32") };
        foreach (var (extension, algorithm) in candidates)
        {
            IEnumerable<string> files;
            try { files = Directory.EnumerateFiles(folder, "*" + extension).ToArray(); }
            catch (IOException) { continue; }
            catch (UnauthorizedAccessException) { continue; }
            foreach (var file in files.OrderByDescending(file => Path.GetFileNameWithoutExtension(file).Equals(name, StringComparison.OrdinalIgnoreCase)))
            {
                string[] lines;
                try
                {
                    if (new FileInfo(file).Length > 4 * 1024 * 1024) continue;
                    lines = File.ReadAllLines(file);
                }
                catch (IOException) { continue; }
                catch (UnauthorizedAccessException) { continue; }
                var namedAfterFile = Path.GetFileNameWithoutExtension(file).Equals(name, StringComparison.OrdinalIgnoreCase);
                foreach (var raw in lines)
                {
                    var line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith(';') || line.StartsWith('#')) continue;
                    if (algorithm == "CRC32")
                    {
                        var sfv = SfvLine.Match(line);
                        if (sfv.Success && SameName(sfv.Groups["name"].Value, name)) return (algorithm, sfv.Groups["hash"].Value, Path.GetFileName(file));
                        continue;
                    }
                    var bsd = BsdLine.Match(line);
                    if (bsd.Success && SameName(bsd.Groups["name"].Value, name)) return (algorithm, bsd.Groups["hash"].Value, Path.GetFileName(file));
                    var hash = HashLine.Match(line);
                    if (hash.Success && SameName(hash.Groups["name"].Value, name)) return (algorithm, hash.Groups["hash"].Value, Path.GetFileName(file));
                    // A file named after the download may hold just the hash.
                    if (namedAfterFile && Regex.IsMatch(line, "^[0-9a-fA-F]{32,128}$")) return (algorithm, line, Path.GetFileName(file));
                }
            }
        }
        return null;
    }

    private static bool SameName(string listed, string name) =>
        string.Equals(Path.GetFileName(listed.Trim().Replace('\\', '/')), name, StringComparison.OrdinalIgnoreCase);

    private static class Crc32
    {
        private static readonly uint[] Table = Enumerable.Range(0, 256).Select(index =>
        {
            var value = (uint)index;
            for (var bit = 0; bit < 8; bit++) value = (value & 1) != 0 ? 0xEDB88320u ^ (value >> 1) : value >> 1;
            return value;
        }).ToArray();

        public static async Task<uint> ComputeAsync(Stream stream, CancellationToken token)
        {
            var crc = 0xFFFFFFFFu;
            var buffer = new byte[1 << 20];
            int read;
            while ((read = await stream.ReadAsync(buffer, token).ConfigureAwait(false)) > 0)
                for (var index = 0; index < read; index++)
                    crc = Table[(crc ^ buffer[index]) & 0xFF] ^ (crc >> 8);
            return crc ^ 0xFFFFFFFFu;
        }
    }
}
