using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using DownloadManager.App.Bridge;
using DownloadManager.App.Dialogs;
using DownloadManager.App.Settings;
using DownloadManager.Core.Downloads;
using DownloadManager.Core.Plugins;

namespace DownloadManager.App;

public partial class MainWindow : Window
{
    private readonly SettingsStore _settings = new();
    private readonly DownloadCoordinator _downloads;
    private readonly Dictionary<Guid, DownloadProgressWindow> _progressWindows = [];
    private readonly NativeCapturePipeServer _captureServer;
    private readonly ICollectionView _itemsView;
    private QueueFilter _filter;

    public ObservableCollection<DownloadItem> Items => _downloads.Items;
    public DownloadItem? SelectedItem { get; set; }

    public MainWindow()
    {
        InitializeComponent();
        DataContext = this;
        _settings.Load();
        _downloads = new DownloadCoordinator();
        _downloads.BrotherMode = _settings.Current.BrotherMode;
        _downloads.BrotherModeStartedAt = DateTimeOffset.Now;
        _itemsView = CollectionViewSource.GetDefaultView(Items);
        _itemsView.Filter = MatchesCurrentFilter;
        foreach (var item in Items) item.PropertyChanged += Item_PropertyChanged;
        Items.CollectionChanged += Items_CollectionChanged;
        _downloads.PersistenceFailed += Downloads_PersistenceFailed;
        _downloads.StartRestoredTransfers();
        _captureServer = new NativeCapturePipeServer(HandleBridgeMessageAsync);
        Loaded += MainWindow_Loaded;
        UpdateQueueSummary();
        UpdateBrotherButton();
        if (_downloads.PersistenceError is { } persistenceError) FooterText.Text = persistenceError;
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        _captureServer.Start();
        BridgeStatusText.Text = "Ready for browser requests";
        foreach (var item in Items.Where(item => item.State is not (DownloadState.Completed or DownloadState.Canceled)).ToArray())
            ShowProgressWindow(item);
    }

    private void AddDownload_Click(object sender, RoutedEventArgs e)
    {
        UrlBox.Focus();
        UrlBox.SelectAll();
    }

    private void AddUrl_Click(object sender, RoutedEventArgs e)
    {
        var value = UrlBox.Text.Trim();
        if (!Uri.TryCreate(value, UriKind.Absolute, out var source) || source.Scheme is not ("http" or "https"))
        {
            FooterText.Text = "Enter a direct HTTP or HTTPS download URL.";
            UrlBox.Focus();
            return;
        }

        var candidate = new DownloadCandidate(source, NameFrom(source));
        if (OpenStartDialog(candidate)) UrlBox.Clear();
    }

    private void UrlBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        AddUrl_Click(sender, e);
        e.Handled = true;
    }

    private bool OpenStartDialog(DownloadCandidate candidate)
    {
        var dialog = new StartDownloadWindow(candidate, _settings) { Owner = this, Topmost = true };
        if (dialog.ShowDialog() != true || dialog.Request is null)
        {
            FooterText.Text = "No queue item was added.";
            return false;
        }

        var item = _downloads.Enqueue(dialog.Request);
        ShowProgressWindow(item);
        FooterText.Text = item.Request.NotBefore is { } later
            ? $"Added for {later.ToLocalTime():g}."
            : "Download added to the queue.";
        return true;
    }

    private async Task<string> HandleBridgeMessageAsync(System.Text.Json.JsonElement request)
    {
        var type = request.TryGetProperty("type", out var typeValue) ? typeValue.GetString() : null;
        var id = request.TryGetProperty("id", out var idValue) ? idValue.GetString() : null;
        if (type == "status")
            return JsonSerializer.Serialize(new { type = "status", id, connected = true });

        if (type is not ("capture" or "manual-capture"))
            return JsonSerializer.Serialize(new { id, status = "error", message = "Unsupported browser request." });

        var rawUrl = ReadString(request, "url");
        if (!Uri.TryCreate(rawUrl, UriKind.Absolute, out var source) || source.Scheme is not ("http" or "https"))
            return JsonSerializer.Serialize(new { id, status = "error", message = "The captured address must use HTTP or HTTPS." });

        var fileName = ReadString(request, "fileName");
        if (string.IsNullOrWhiteSpace(fileName)) fileName = NameFrom(source);
        var contentType = ReadString(request, "contentType");
        var referrer = ReadString(request, "referrer");
        long? expectedBytes = request.TryGetProperty("expectedBytes", out var byteValue) && byteValue.TryGetInt64(out var size) && size >= 0
            ? size
            : null;

        var candidate = new DownloadCandidate(source, Path.GetFileName(fileName), contentType, expectedBytes, referrer);
        var operation = Dispatcher.InvokeAsync(() => PromptForCaptureAsync(candidate, id));
        return await await operation.Task.ConfigureAwait(false);
    }

    private Task<string> PromptForCaptureAsync(DownloadCandidate candidate, string? id)
    {
        var accepted = OpenStartDialog(candidate);
        return Task.FromResult(JsonSerializer.Serialize(new
        {
            id,
            status = accepted ? "accepted" : "canceled"
        }));
    }

    private void ShowProgressWindow(DownloadItem item)
    {
        var window = new DownloadProgressWindow(item, _downloads) { Owner = this, Topmost = true };
        _progressWindows[item.Id] = window;
        window.Closed += (_, _) => _progressWindows.Remove(item.Id);
        window.Show();
    }

    private void Items_CollectionChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems is not null)
            foreach (DownloadItem item in e.NewItems)
                item.PropertyChanged += Item_PropertyChanged;
        if (e.OldItems is not null)
            foreach (DownloadItem item in e.OldItems)
                item.PropertyChanged -= Item_PropertyChanged;
        UpdateQueueSummary();
    }

    private void Item_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(DownloadItem.State)) return;
        Dispatcher.BeginInvoke(() =>
        {
            _itemsView.Refresh();
            UpdateQueueSummary();
        });
    }

    private void Downloads_PersistenceFailed(string message)
    {
        Dispatcher.BeginInvoke(() => FooterText.Text = message);
    }

    private bool MatchesCurrentFilter(object value)
    {
        if (value is not DownloadItem item) return false;
        return _filter switch
        {
            QueueFilter.Active => item.State is DownloadState.Downloading or DownloadState.Paused or DownloadState.Queued or DownloadState.Deferred,
            QueueFilter.Completed => item.State == DownloadState.Completed,
            QueueFilter.Attention => item.State == DownloadState.Failed,
            _ => true
        };
    }

    private void SetFilter(QueueFilter filter, string title)
    {
        _filter = filter;
        QueueTitleText.Text = title;
        _itemsView.Refresh();
        UpdateQueueSummary();
    }

    private void ShowAll_Click(object sender, RoutedEventArgs e) => SetFilter(QueueFilter.All, "All downloads");
    private void ShowActive_Click(object sender, RoutedEventArgs e) => SetFilter(QueueFilter.Active, "In progress");
    private void ShowCompleted_Click(object sender, RoutedEventArgs e) => SetFilter(QueueFilter.Completed, "Completed");
    private void ShowAttention_Click(object sender, RoutedEventArgs e) => SetFilter(QueueFilter.Attention, "Needs attention");

    private void UpdateQueueSummary()
    {
        var active = Items.Count(item => item.State is DownloadState.Downloading or DownloadState.Paused or DownloadState.Queued or DownloadState.Deferred);
        var completed = Items.Count(item => item.State == DownloadState.Completed);
        var failed = Items.Count(item => item.State == DownloadState.Failed);
        QueueSummaryText.Text = Items.Count == 0
            ? "No transfers yet"
            : $"{active} active · {completed} complete · {failed} need attention";
        EmptyState.Visibility = Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        QueueGrid.Visibility = Items.Count == 0 ? Visibility.Hidden : Visibility.Visible;
    }

    private void PauseSelected_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedItem is { } item) _downloads.Pause(item);
    }

    private void ResumeSelected_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedItem is { } item) _downloads.Resume(item);
    }

    private void CancelSelected_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedItem is { } item) _downloads.Cancel(item);
    }

    private void QueueGrid_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (SelectedItem is not { } item) return;
        if (_progressWindows.TryGetValue(item.Id, out var existing))
        {
            existing.Activate();
            existing.Topmost = true;
            return;
        }
        ShowProgressWindow(item);
    }

    private void BrotherMode_Click(object sender, RoutedEventArgs e)
    {
        var existing = _settings.Current.BrotherMode;
        var updated = existing with { Enabled = !existing.Enabled };
        if (updated.Enabled && !existing.Enabled) _downloads.BrotherModeStartedAt = DateTimeOffset.Now;
        ApplyBrotherSettings(updated);
        FooterText.Text = updated.Enabled ? "Brother Mode is active." : "Brother Mode is off.";
    }

    private void BrotherModeSettings_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new BrotherModeDialog(_settings.Current.BrotherMode) { Owner = this };
        if (dialog.ShowDialog() != true || dialog.UpdatedSettings is null) return;
        var wasEnabled = _settings.Current.BrotherMode.Enabled;
        if (!wasEnabled && dialog.UpdatedSettings.Enabled) _downloads.BrotherModeStartedAt = DateTimeOffset.Now;
        ApplyBrotherSettings(dialog.UpdatedSettings);
        FooterText.Text = "Brother Mode settings saved.";
    }

    private void ApplyBrotherSettings(BrotherModeSettings settings)
    {
        _downloads.BrotherMode = settings;
        _settings.Save(_settings.Current with { BrotherMode = settings });
        UpdateBrotherButton();
    }

    private void UpdateBrotherButton()
    {
        BrotherModeButton.Content = _settings.Current.BrotherMode.Enabled ? "Brother is mad · On" : "Brother is mad";
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        _captureServer.Dispose();
        _downloads.Dispose();
    }

    private static string NameFrom(Uri uri)
    {
        var pluginName = HosterPluginRegistry.Default.GetSuggestedFileName(uri);
        if (!string.IsNullOrWhiteSpace(pluginName)) return pluginName;
        var name = Uri.UnescapeDataString(Path.GetFileName(uri.AbsolutePath));
        return string.IsNullOrWhiteSpace(name) ? "download" : name;
    }

    private static string? ReadString(System.Text.Json.JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var value) && value.ValueKind == System.Text.Json.JsonValueKind.String
            ? value.GetString()
            : null;

    private enum QueueFilter { All, Active, Completed, Attention }
}
