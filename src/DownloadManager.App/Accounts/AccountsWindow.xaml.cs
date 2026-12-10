using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DownloadManager.App.Settings;
using DownloadManager.App.Theme;
using DownloadManager.Core.Reconnect;
using Microsoft.Win32;

namespace DownloadManager.App.Accounts;

/// <summary>Edits host accounts and the reconnect settings, and can run a reconnect on request.</summary>
public partial class AccountsWindow : Window
{
    private readonly SettingsStore _settings;
    private readonly Reconnector _reconnector;
    private readonly Action _applied;
    private readonly ObservableCollection<AccountRow> _rows = [];
    private readonly ObservableCollection<ProxyRow> _proxies = [];
    private SearchMatcher _search = SearchMatcher.Everything;
    private CancellationTokenSource? _reconnecting;

    public AccountsWindow(SettingsStore settings, Reconnector reconnector, Action applied)
    {
        InitializeComponent();
        WindowFrame.Attach(this);
        _settings = settings;
        _reconnector = reconnector;
        _applied = applied;
        foreach (var saved in settings.Current.Accounts) _rows.Add(AccountRow.From(AccountSecrets.Load(saved)));
        AccountList.ItemsSource = _rows;
        _rows.CollectionChanged += (_, _) => Refresh();
        var proxy = AccountSecrets.UnprotectProxies(settings.Current.Proxy);
        foreach (var entry in proxy.Proxies) _proxies.Add(ProxyRow.From(entry));
        ProxyList.ItemsSource = _proxies;
        _proxies.CollectionChanged += (_, _) => Refresh();
        ProxyModeBox.SelectedIndex = (int)proxy.Mode;

        var reconnect = settings.Current.Reconnect;
        ReconnectSwitch.IsChecked = reconnect.Enabled;
        AutomaticSwitch.IsChecked = reconnect.Automatic;
        MethodBox.SelectedIndex = (int)reconnect.Method;
        ProgramBox.Text = reconnect.Program;
        ArgumentsBox.Text = reconnect.Arguments;
        UrlBox.Text = reconnect.Url;
        HttpMethodBox.SelectedIndex = string.Equals(reconnect.HttpMethod, "GET", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        WaitBox.Text = reconnect.WaitSeconds.ToString(CultureInfo.InvariantCulture);
        PerHourBox.Text = reconnect.MaxPerHour.ToString(CultureInfo.InvariantCulture);
        ReconnectStatus.Text = _reconnector.Last is { } last
            ? $"Last reconnect {last.At:t}: {last.Message}"
            : "No reconnect yet in this session.";
        _reconnector.StatusChanged += Reconnector_StatusChanged;
        Closed += (_, _) =>
        {
            _reconnector.StatusChanged -= Reconnector_StatusChanged;
            _reconnecting?.Cancel();
        };
        Refresh();
    }

    private void Reconnector_StatusChanged(string message) => Dispatcher.BeginInvoke(() => ReconnectStatus.Text = message);

    private void Refresh()
    {
        foreach (var row in _rows) row.Visible = _search.Matches(row.Name, row.Host, row.UserName);
        var shown = _rows.Count(row => row.Visible);
        AccountsEmpty.Visibility = shown == 0 ? Visibility.Visible : Visibility.Collapsed;
        AccountsEmpty.Text = _rows.Count == 0 ? "No accounts yet." : "No account matches the search.";
        foreach (var row in _proxies) row.Visible = _search.Matches(row.Name, row.Host, row.Hosts);
        var proxiesShown = _proxies.Count(row => row.Visible);
        ProxyEmpty.Visibility = proxiesShown == 0 ? Visibility.Visible : Visibility.Collapsed;
        ProxyEmpty.Text = _proxies.Count == 0
            ? (ProxyModeBox.SelectedIndex == 2 ? "No proxies yet, so every host connects directly." : "No proxies yet.")
            : "No proxy matches the search.";
        ProxySection.Visibility = _search.IsEmpty || proxiesShown > 0 || _search.Matches("proxy proxies socks http connect directly windows")
            ? Visibility.Visible : Visibility.Collapsed;
        ReconnectSection.Visibility = _search.IsEmpty || _search.Matches("reconnect router internet address program page hour")
            ? Visibility.Visible : Visibility.Collapsed;
        var enabled = ReconnectSwitch.IsChecked == true;
        AutomaticSwitch.IsEnabled = enabled;
        ReconnectNowButton.IsEnabled = enabled && !_reconnector.IsRunning;
    }

    private void Search_Changed(object sender, RoutedEventArgs e)
    {
        _search = SearchMatcher.Create(SearchBox.Text, RegexToggle.IsChecked == true);
        Refresh();
    }

    private void AddAccount_Click(object sender, RoutedEventArgs e)
    {
        if (SearchBox.Text.Length > 0) SearchBox.Text = string.Empty;
        _rows.Add(new AccountRow { Name = $"Account {_rows.Count + 1}" });
    }

    private void RemoveAccount_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is AccountRow row) _rows.Remove(row);
    }

    private void Secret_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is PasswordBox { Tag: AccountRow row } box && box.Password != row.Secret) box.Password = row.Secret;
    }

    private void Secret_Changed(object sender, RoutedEventArgs e)
    {
        if (sender is PasswordBox { Tag: AccountRow row } box) row.Secret = box.Password;
    }

    private void AddProxy_Click(object sender, RoutedEventArgs e)
    {
        if (SearchBox.Text.Length > 0) SearchBox.Text = string.Empty;
        _proxies.Add(new ProxyRow { Name = $"Proxy {_proxies.Count + 1}" });
        if (ProxyModeBox.SelectedIndex != 2) ProxyModeBox.SelectedIndex = 2;
    }

    private void RemoveProxy_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is ProxyRow row) _proxies.Remove(row);
    }

    private void ProxyPassword_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is PasswordBox { Tag: ProxyRow row } box && box.Password != row.Password) box.Password = row.Password;
    }

    private void ProxyPassword_Changed(object sender, RoutedEventArgs e)
    {
        if (sender is PasswordBox { Tag: ProxyRow row } box) row.Password = box.Password;
    }

    private void ProxyMode_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded) Refresh();
    }

    private void Reconnect_Changed(object sender, RoutedEventArgs e)
    {
        if (IsLoaded) Refresh();
    }

    private void Method_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (ProgramPanel is null || UrlPanel is null) return;
        var program = MethodBox.SelectedIndex != 1;
        ProgramPanel.Visibility = program ? Visibility.Visible : Visibility.Collapsed;
        UrlPanel.Visibility = program ? Visibility.Collapsed : Visibility.Visible;
    }

    private void BrowseProgram_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Choose the reconnect program or script",
            Filter = "Programs and scripts (*.exe;*.bat;*.cmd)|*.exe;*.bat;*.cmd|All files (*.*)|*.*"
        };
        if (dialog.ShowDialog(this) == true) ProgramBox.Text = dialog.FileName;
    }

    /// <summary>The reconnect settings in the form, or null with the problem shown.</summary>
    private ReconnectSettings? ReadReconnect()
    {
        if (!int.TryParse(WaitBox.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var wait) || wait is < 5 or > 600)
            return Fail("Wait for the line takes 5 to 600 seconds.", WaitBox);
        if (!int.TryParse(PerHourBox.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var perHour) || perHour is < 1 or > 60)
            return Fail("At most per hour takes 1 to 60.", PerHourBox);
        var settings = new ReconnectSettings
        {
            Enabled = ReconnectSwitch.IsChecked == true,
            Automatic = AutomaticSwitch.IsChecked == true,
            Method = MethodBox.SelectedIndex == 1 ? ReconnectMethod.HttpRequest : ReconnectMethod.RunProgram,
            Program = ProgramBox.Text.Trim(),
            Arguments = ArgumentsBox.Text.Trim(),
            Url = UrlBox.Text.Trim(),
            HttpMethod = HttpMethodBox.SelectedIndex == 1 ? "GET" : "POST",
            WaitSeconds = wait,
            MaxPerHour = perHour
        };
        if (settings.Problem is { } problem) return Fail(problem, settings.Method == ReconnectMethod.HttpRequest ? UrlBox : ProgramBox);
        return settings;
    }

    private ReconnectSettings? Fail(string message, Control field)
    {
        StatusText.Text = message;
        StatusText.Foreground = (System.Windows.Media.Brush)FindResource("WarmBrush");
        Motion.Shake(field);
        field.Focus();
        return null;
    }

    private bool SaveAll()
    {
        if (_rows.Select(row => row.Problem).FirstOrDefault(problem => problem is not null) is { } accountProblem)
        {
            StatusText.Text = accountProblem;
            StatusText.Foreground = (System.Windows.Media.Brush)FindResource("WarmBrush");
            Motion.Shake(StatusText);
            return false;
        }
        if (_proxies.Select(row => row.Problem).FirstOrDefault(problem => problem is not null) is { } proxyProblem)
        {
            StatusText.Text = proxyProblem;
            StatusText.Foreground = (System.Windows.Media.Brush)FindResource("WarmBrush");
            Motion.Shake(StatusText);
            return false;
        }
        if (ReadReconnect() is not { } reconnect) return false;
        var proxy = new DownloadManager.Core.Network.ProxySettings
        {
            Mode = (DownloadManager.Core.Network.ProxyMode)Math.Clamp(ProxyModeBox.SelectedIndex, 0, 2),
            Proxies = _proxies.Select(row => row.Build()).ToArray()
        };
        _settings.Save(_settings.Current with
        {
            Accounts = _rows.Select(row => AccountSecrets.Save(row.Build())).ToArray(),
            Reconnect = reconnect,
            Proxy = AccountSecrets.ProtectProxies(proxy)
        });
        _applied();
        return true;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (SaveAll()) DialogResult = true;
    }

    private async void ReconnectNow_Click(object sender, RoutedEventArgs e)
    {
        if (!SaveAll()) return;
        StatusText.Text = "Saved.";
        StatusText.Foreground = (System.Windows.Media.Brush)FindResource("MutedBrush");
        ReconnectNowButton.IsEnabled = false;
        _reconnecting = new CancellationTokenSource();
        try
        {
            var result = await _reconnector.ReconnectAsync("asked from Accounts and reconnect", _reconnecting.Token);
            ReconnectStatus.Text = result.Message;
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            if (IsLoaded) Refresh();
        }
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) return;
        switch (e.Key)
        {
            case Key.S: Save_Click(this, e); e.Handled = true; break;
            case Key.N: AddAccount_Click(this, e); e.Handled = true; break;
            case Key.F: SearchBox.Focus(); SearchBox.SelectAll(); e.Handled = true; break;
        }
    }
}
