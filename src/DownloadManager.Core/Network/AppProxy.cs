using System.Net;
using System.Text.RegularExpressions;

namespace DownloadManager.Core.Network;

public enum ProxyMode
{
    /// <summary>Use the Windows proxy settings, as the app did before proxies could be chosen.</summary>
    System,
    /// <summary>Connect directly, ignoring the Windows proxy settings.</summary>
    Direct,
    /// <summary>Use the first proxy whose host list matches; hosts no proxy lists connect directly.</summary>
    Rules
}

public enum ProxyKind
{
    Http,
    Socks5,
    Socks4
}

/// <summary>One proxy server, after JDownloader's proxy manager, with the hosts it is used for.</summary>
public sealed record ProxyEntry(
    string Name,
    bool Enabled,
    ProxyKind Kind,
    string Host,
    int Port,
    string? UserName,
    string? Password,
    IReadOnlyList<string> Hosts)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public Uri Address => new($"{Kind switch { ProxyKind.Socks5 => "socks5", ProxyKind.Socks4 => "socks4", _ => "http" }}://{Host.Trim()}:{Port}");

    /// <summary>True for every host when the list is empty or holds "*"; otherwise for listed hosts, their subdomains, or *.pattern matches.</summary>
    public bool Covers(string host)
    {
        if (!Enabled) return false;
        if (Hosts.Count == 0) return true;
        host = host.ToLowerInvariant();
        foreach (var raw in Hosts)
        {
            var pattern = raw.Trim().ToLowerInvariant();
            if (pattern.Length == 0) continue;
            if (pattern == "*") return true;
            if (pattern.Contains('*'))
            {
                if (Regex.IsMatch(host, "^" + Regex.Escape(pattern).Replace("\\*", ".*") + "$", RegexOptions.None, TimeSpan.FromMilliseconds(50))) return true;
                continue;
            }
            if (host == pattern || host.EndsWith("." + pattern, StringComparison.Ordinal)) return true;
        }
        return false;
    }

    [System.Text.Json.Serialization.JsonIgnore]
    public string? Problem =>
        string.IsNullOrWhiteSpace(Host) || Host.Contains("://") || Host.Contains(' ') ? $"“{Name}” needs a proxy host name or address, without http://." :
        Port is < 1 or > 65535 ? $"“{Name}” needs a port from 1 to 65535." :
        null;
}

/// <summary>Proxy choices every download, link check and site rule request goes through.</summary>
public sealed record ProxySettings
{
    public ProxyMode Mode { get; init; } = ProxyMode.System;
    public IReadOnlyList<ProxyEntry> Proxies { get; init; } = [];
}

/// <summary>
/// The proxy the app's HTTP clients use. It reads the current settings on every request, so a change applies to
/// new connections at once. Proxy passwords are answered per proxy through <see cref="ICredentials"/>.
/// </summary>
public sealed class AppProxy : IWebProxy, ICredentials
{
    public static AppProxy Instance { get; } = new();

    private static volatile ProxySettings _settings = new();

    public static ProxySettings Settings
    {
        get => _settings;
        set => _settings = value ?? new ProxySettings();
    }

    public ICredentials? Credentials
    {
        get => this;
        set { }
    }

    /// <summary>The proxy for an address, or null to connect directly.</summary>
    public static ProxyEntry? EntryFor(Uri destination) =>
        _settings.Mode == ProxyMode.Rules ? _settings.Proxies.FirstOrDefault(proxy => proxy.Problem is null && proxy.Covers(destination.Host)) : null;

    public Uri? GetProxy(Uri destination)
    {
        var settings = _settings;
        if (settings.Mode == ProxyMode.System)
        {
            var system = HttpClient.DefaultProxy;
            return system.IsBypassed(destination) ? null : system.GetProxy(destination);
        }
        return EntryFor(destination)?.Address;
    }

    public bool IsBypassed(Uri host)
    {
        var settings = _settings;
        if (settings.Mode == ProxyMode.Direct || host.IsLoopback) return true;
        if (settings.Mode == ProxyMode.System) return HttpClient.DefaultProxy.IsBypassed(host);
        return EntryFor(host) is null;
    }

    public NetworkCredential? GetCredential(Uri uri, string authType)
    {
        if (_settings.Mode == ProxyMode.System) return HttpClient.DefaultProxy.Credentials?.GetCredential(uri, authType);
        var entry = _settings.Proxies.FirstOrDefault(proxy => proxy.Enabled &&
            string.Equals(proxy.Host.Trim(), uri.Host, StringComparison.OrdinalIgnoreCase) && proxy.Port == uri.Port);
        return entry is { UserName.Length: > 0 } ? new NetworkCredential(entry.UserName, entry.Password ?? string.Empty) : null;
    }
}
