using System.ComponentModel;
using System.Runtime.CompilerServices;
using DownloadManager.Core.Accounts;

namespace DownloadManager.App.Accounts;

/// <summary>An editable account in the accounts window.</summary>
public sealed class AccountRow : INotifyPropertyChanged
{
    private string _name = "New account";
    private bool _enabled = true;
    private string _host = string.Empty;
    private int _kindIndex;
    private string _userName = string.Empty;
    private string _secret = string.Empty;
    private string _headerName = "X-Api-Key";
    private bool _visible = true;

    public event PropertyChangedEventHandler? PropertyChanged;

    public static string[] KindOptions { get; } = ["User name and password", "API token (Bearer)", "Browser cookie", "Custom header"];

    public string Name { get => _name; set => Set(ref _name, value); }
    public bool Enabled { get => _enabled; set => Set(ref _enabled, value); }
    public string Host { get => _host; set => Set(ref _host, value); }
    public int KindIndex
    {
        get => _kindIndex;
        set
        {
            Set(ref _kindIndex, value);
            Raise(nameof(NeedsUserName));
            Raise(nameof(NeedsHeaderName));
            Raise(nameof(SecretLabel));
        }
    }
    public string UserName { get => _userName; set => Set(ref _userName, value); }
    public string Secret { get => _secret; set => Set(ref _secret, value); }
    public string HeaderName { get => _headerName; set => Set(ref _headerName, value); }
    public bool Visible { get => _visible; set => Set(ref _visible, value); }

    public bool NeedsUserName => _kindIndex == (int)AccountKind.Basic;
    public bool NeedsHeaderName => _kindIndex == (int)AccountKind.Header;
    public string SecretLabel => (AccountKind)_kindIndex switch
    {
        AccountKind.Basic => "PASSWORD",
        AccountKind.Bearer => "TOKEN",
        AccountKind.Cookie => "COOKIE HEADER VALUE",
        _ => "HEADER VALUE"
    };

    /// <summary>What is missing before this account can be saved, or null.</summary>
    public string? Problem
    {
        get
        {
            var host = _host.Trim();
            if (host.Length == 0) return $"“{_name}” needs a host, such as example.com.";
            if (host.Contains("://") || host.Contains('/') || host.Contains(' ')) return $"“{_name}”: enter only the host name, such as example.com.";
            if (_secret.Length == 0) return $"“{_name}” needs its {SecretLabel.ToLowerInvariant()}.";
            if (NeedsUserName && _userName.Trim().Length == 0) return $"“{_name}” needs a user name.";
            if (NeedsHeaderName && _headerName.Trim().Length == 0) return $"“{_name}” needs a header name.";
            return null;
        }
    }

    public HostAccount Build() => new(
        string.IsNullOrWhiteSpace(_name) ? _host.Trim() : _name.Trim(),
        _enabled,
        _host.Trim(),
        (AccountKind)Math.Clamp(_kindIndex, 0, 3),
        NeedsUserName ? _userName.Trim() : null,
        _secret,
        NeedsHeaderName ? _headerName.Trim() : null);

    public static AccountRow From(HostAccount account) => new()
    {
        _name = account.Name,
        _enabled = account.Enabled,
        _host = account.Host,
        _kindIndex = (int)account.Kind,
        _userName = account.UserName ?? string.Empty,
        _secret = account.Secret,
        _headerName = account.HeaderName ?? "X-Api-Key"
    };

    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        Raise(name);
    }

    private void Raise(string? name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
