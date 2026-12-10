using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace DownloadManager.Core.ClickNLoad;

/// <summary>Links a website handed over with Click'n'Load, with the package name and passwords it gave.</summary>
public sealed record ClickNLoadBatch(IReadOnlyList<Uri> Links, string? PackageName, IReadOnlyList<string> Passwords, string? Source);

/// <summary>
/// Decodes Click'n'Load 2 requests, the public protocol JDownloader listens for on 127.0.0.1:9666.
/// <c>/flash/add</c> carries plain links; <c>/flash/addcrypted2</c> carries links encrypted with AES-128-CBC,
/// whose key (also used as the IV) is the hex string returned by the small JavaScript function in <c>jk</c>.
/// The JavaScript is never run: only a literal hex string is accepted from it.
/// </summary>
public static class ClickNLoadDecoder
{
    private static readonly Regex HexReturn = new(@"return\s*['""]([0-9a-fA-F]{32})['""]", RegexOptions.Compiled);
    private static readonly Regex HexLiteral = new(@"^[0-9a-fA-F]{32}$", RegexOptions.Compiled);
    private static readonly Regex LinkPattern = new(@"(?:https?|ftp)://[^\s""'<>]+", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static ClickNLoadBatch FromPlain(IReadOnlyDictionary<string, string> form) =>
        new(Links(form.GetValueOrDefault("urls")), Clean(form.GetValueOrDefault("package")), Passwords(form.GetValueOrDefault("passwords")), Clean(form.GetValueOrDefault("source")));

    /// <summary>Decrypts an addcrypted2 form. Throws <see cref="FormatException"/> when the key or data cannot be read.</summary>
    public static ClickNLoadBatch FromCrypted(IReadOnlyDictionary<string, string> form)
    {
        var key = KeyFrom(form.GetValueOrDefault("jk")) ?? throw new FormatException("The page did not send a readable key.");
        var data = form.GetValueOrDefault("crypted") ?? throw new FormatException("The page sent no links.");
        byte[] cipher;
        try
        {
            cipher = Convert.FromBase64String(data.Trim().Replace(' ', '+'));
        }
        catch (FormatException)
        {
            throw new FormatException("The encrypted links are not valid Base64.");
        }
        if (cipher.Length == 0 || cipher.Length % 16 != 0) throw new FormatException("The encrypted links have an invalid length.");
        using var aes = Aes.Create();
        aes.Key = key;
        var plain = aes.DecryptCbc(cipher, key, PaddingMode.None);
        var text = Encoding.UTF8.GetString(plain).TrimEnd('\0');
        return new ClickNLoadBatch(Links(text), Clean(form.GetValueOrDefault("package")), Passwords(form.GetValueOrDefault("passwords")), Clean(form.GetValueOrDefault("source")));
    }

    /// <summary>The 16-byte key from a jk value: a bare hex string, or a function that only returns one.</summary>
    public static byte[]? KeyFrom(string? jk)
    {
        if (string.IsNullOrWhiteSpace(jk)) return null;
        var value = jk.Trim();
        var hex = HexLiteral.IsMatch(value) ? value : HexReturn.Match(value) is { Success: true } match ? match.Groups[1].Value : null;
        return hex is null ? null : Convert.FromHexString(hex);
    }

    /// <summary>Encrypts links the way a Click'n'Load page does, for tests and for the built-in test page.</summary>
    public static string Encrypt(string links, byte[] key)
    {
        var bytes = Encoding.UTF8.GetBytes(links);
        var padded = new byte[(bytes.Length + 15) / 16 * 16];
        bytes.CopyTo(padded, 0);
        using var aes = Aes.Create();
        aes.Key = key;
        return Convert.ToBase64String(aes.EncryptCbc(padded, key, PaddingMode.None));
    }

    private static IReadOnlyList<Uri> Links(string? text) =>
        string.IsNullOrEmpty(text) ? [] :
        LinkPattern.Matches(text)
            .Select(match => Uri.TryCreate(match.Value.TrimEnd('.', ',', ';', ')'), UriKind.Absolute, out var uri) ? uri : null)
            .OfType<Uri>()
            .DistinctBy(uri => uri.AbsoluteUri)
            .Take(5000)
            .ToList();

    private static IReadOnlyList<string> Passwords(string? text) =>
        string.IsNullOrWhiteSpace(text) ? [] : text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct().Take(50).ToList();

    private static string? Clean(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        return trimmed.Length > 200 ? trimmed[..200] : trimmed;
    }
}
