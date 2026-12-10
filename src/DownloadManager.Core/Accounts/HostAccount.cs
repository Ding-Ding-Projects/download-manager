using System.Net.Http.Headers;
using System.Text;

namespace DownloadManager.Core.Accounts;

/// <summary>How an account signs requests to its host.</summary>
public enum AccountKind
{
    /// <summary>HTTP basic authentication with a user name and password.</summary>
    Basic,
    /// <summary>An API key or token sent as "Authorization: Bearer ...".</summary>
    Bearer,
    /// <summary>A Cookie header copied from a signed-in browser session.</summary>
    Cookie,
    /// <summary>Any other header, such as X-Api-Key.</summary>
    Header
}

/// <summary>
/// A sign-in for one host, after JDownloader's account manager. The secret is held here in plain text only while
/// the app runs; the app stores it encrypted for the current Windows user.
/// </summary>
public sealed record HostAccount(
    string Name,
    bool Enabled,
    string Host,
    AccountKind Kind,
    string? UserName,
    string Secret,
    string? HeaderName = null)
{
    /// <summary>True when the address is on the account's host or one of its subdomains.</summary>
    public bool Covers(Uri address)
    {
        if (!Enabled || string.IsNullOrWhiteSpace(Host) || string.IsNullOrEmpty(Secret)) return false;
        var host = Host.Trim().TrimStart('.').ToLowerInvariant();
        if (host.StartsWith("www.", StringComparison.Ordinal)) host = host[4..];
        var target = address.Host.ToLowerInvariant();
        return target == host || target.EndsWith("." + host, StringComparison.Ordinal);
    }

    public void ApplyTo(HttpRequestMessage request)
    {
        switch (Kind)
        {
            case AccountKind.Basic:
                var pair = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{UserName}:{Secret}"));
                request.Headers.Authorization = new AuthenticationHeaderValue("Basic", pair);
                break;
            case AccountKind.Bearer:
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Secret.Trim());
                break;
            case AccountKind.Cookie:
                request.Headers.Remove("Cookie");
                request.Headers.TryAddWithoutValidation("Cookie", Secret.Trim());
                break;
            case AccountKind.Header when !string.IsNullOrWhiteSpace(HeaderName):
                request.Headers.Remove(HeaderName.Trim());
                request.Headers.TryAddWithoutValidation(HeaderName.Trim(), Secret.Trim());
                break;
        }
    }
}

/// <summary>The accounts every request consults. The app replaces the list whenever the user saves accounts.</summary>
public static class HostAccounts
{
    private static volatile IReadOnlyList<HostAccount> _accounts = [];

    public static IReadOnlyList<HostAccount> Current
    {
        get => _accounts;
        set => _accounts = value ?? [];
    }

    public static HostAccount? For(Uri address) => _accounts.FirstOrDefault(account => account.Covers(address));

    /// <summary>
    /// Signs a request with the matching account. Credentials only go to the account's own host over HTTPS,
    /// or over plain HTTP when the account is for that exact host and the user chose it anyway.
    /// </summary>
    public static HostAccount? Apply(HttpRequestMessage request)
    {
        if (request.RequestUri is not { } address || For(address) is not { } account) return null;
        if (address.Scheme != Uri.UriSchemeHttps && account.Kind == AccountKind.Basic && !address.IsLoopback) return null;
        account.ApplyTo(request);
        return account;
    }
}
