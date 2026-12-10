using System.Security.Cryptography;
using System.Text;
using DownloadManager.Core.Accounts;

namespace DownloadManager.App.Accounts;

/// <summary>An account as saved in the settings file: the secret is encrypted for the current Windows user.</summary>
public sealed record SavedAccount(
    string Name,
    bool Enabled,
    string Host,
    AccountKind Kind,
    string? UserName,
    string ProtectedSecret,
    string? HeaderName = null);

/// <summary>Encrypts account secrets with Windows data protection, so only this Windows user on this PC can read them.</summary>
public static class AccountSecrets
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("DownloadManager.Accounts.v1");

    public static string Protect(string secret) =>
        secret.Length == 0 ? string.Empty
            : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(secret), Entropy, DataProtectionScope.CurrentUser));

    /// <summary>The plain secret, or an empty string when it was saved by another user or PC.</summary>
    public static string Unprotect(string protectedSecret)
    {
        if (string.IsNullOrEmpty(protectedSecret)) return string.Empty;
        try
        {
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(protectedSecret), Entropy, DataProtectionScope.CurrentUser));
        }
        catch (Exception exception) when (exception is CryptographicException or FormatException)
        {
            return string.Empty;
        }
    }

    /// <summary>Proxy passwords are stored encrypted in place of the plain text.</summary>
    public static DownloadManager.Core.Network.ProxySettings ProtectProxies(DownloadManager.Core.Network.ProxySettings settings) =>
        settings with { Proxies = settings.Proxies.Select(proxy => proxy with { Password = proxy.Password is { Length: > 0 } password ? Protect(password) : null }).ToArray() };

    public static DownloadManager.Core.Network.ProxySettings UnprotectProxies(DownloadManager.Core.Network.ProxySettings settings) =>
        settings with { Proxies = settings.Proxies.Select(proxy => proxy with { Password = proxy.Password is { Length: > 0 } password ? Unprotect(password) : null }).ToArray() };

    public static SavedAccount Save(HostAccount account) =>
        new(account.Name, account.Enabled, account.Host, account.Kind, account.UserName, Protect(account.Secret), account.HeaderName);

    public static HostAccount Load(SavedAccount saved) =>
        new(saved.Name, saved.Enabled, saved.Host, saved.Kind, saved.UserName, Unprotect(saved.ProtectedSecret), saved.HeaderName);
}
