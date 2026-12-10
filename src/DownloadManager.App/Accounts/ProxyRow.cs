using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using DownloadManager.Core.Network;

namespace DownloadManager.App.Accounts;

/// <summary>An editable proxy server in the accounts window.</summary>
public sealed class ProxyRow : INotifyPropertyChanged
{
    private string _name = "New proxy";
    private bool _enabled = true;
    private int _kindIndex;
    private string _host = string.Empty;
    private string _port = "8080";
    private string _userName = string.Empty;
    private string _password = string.Empty;
    private string _hosts = "*";
    private bool _visible = true;

    public event PropertyChangedEventHandler? PropertyChanged;

    public static string[] KindOptions { get; } = ["HTTP", "SOCKS5", "SOCKS4"];

    public string Name { get => _name; set => Set(ref _name, value); }
    public bool Enabled { get => _enabled; set => Set(ref _enabled, value); }
    public int KindIndex { get => _kindIndex; set => Set(ref _kindIndex, value); }
    public string Host { get => _host; set => Set(ref _host, value); }
    public string Port { get => _port; set => Set(ref _port, value); }
    public string UserName { get => _userName; set => Set(ref _userName, value); }
    public string Password { get => _password; set => Set(ref _password, value); }
    /// <summary>One host pattern per line; * means every host.</summary>
    public string Hosts { get => _hosts; set => Set(ref _hosts, value); }
    public bool Visible { get => _visible; set => Set(ref _visible, value); }

    public string? Problem => int.TryParse(_port.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out _)
        ? Build().Problem
        : $"“{_name}” needs a port from 1 to 65535.";

    public ProxyEntry Build() => new(
        string.IsNullOrWhiteSpace(_name) ? _host.Trim() : _name.Trim(),
        _enabled,
        (ProxyKind)Math.Clamp(_kindIndex, 0, 2),
        _host.Trim(),
        int.TryParse(_port.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var port) ? port : 0,
        _userName.Trim().Length == 0 ? null : _userName.Trim(),
        _password.Length == 0 ? null : _password,
        _hosts.Split('\n', ',').Select(line => line.Trim()).Where(line => line.Length > 0).ToArray());

    public static ProxyRow From(ProxyEntry entry) => new()
    {
        _name = entry.Name,
        _enabled = entry.Enabled,
        _kindIndex = (int)entry.Kind,
        _host = entry.Host,
        _port = entry.Port.ToString(CultureInfo.InvariantCulture),
        _userName = entry.UserName ?? string.Empty,
        _password = entry.Password ?? string.Empty,
        _hosts = entry.Hosts.Count == 0 ? "*" : string.Join(Environment.NewLine, entry.Hosts)
    };

    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
