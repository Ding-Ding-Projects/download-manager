using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Controls;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using DownloadManager.App.Bridge;
using DownloadManager.App.Dialogs;
using DownloadManager.App.Grabber;
using DownloadManager.App.Machines;
using DownloadManager.App.Shell;
using DownloadManager.App.Settings;
using DownloadManager.App.Theme;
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
    private readonly HashSet<Guid> _freshItems = [];
    private bool _applyingSettings;
    private SearchMatcher _queueSearch = SearchMatcher.Everything;
    private LinkGrabberWindow? _grabber;
    private TrayIcon? _tray;
    private FolderWatcher? _folderWatcher;
    private readonly ObservableCollection<FilterRuleRow> _filterRows = [];
    private readonly ObservableCollection<SchedulerRow> _scheduleRows = [];
    private readonly System.Windows.Threading.DispatcherTimer _scheduleTimer = new() { Interval = TimeSpan.FromSeconds(15) };
    private readonly System.Windows.Threading.DispatcherTimer _speedTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private bool _groupingReady;
    private readonly DownloadManager.Core.Reconnect.Reconnector _reconnector = new();
    private DateTime _scheduleCheckedAt = DateTime.Now;
    private bool _exiting;
    private bool _trayHintShown;
    private readonly bool _startHidden;

    public ObservableCollection<DownloadItem> Items => _downloads.Items;
    public DownloadItem? SelectedItem { get; set; }

    public MainWindow()
    {
        InitializeComponent();
        WindowFrame.Attach(this);
        DataContext = this;
        _settings.Load();
        WindowFrame.ApplyAccent(_settings.Current.AccentHex);
        Motion.Initialize(_settings.Current.MotionEnabled);
        LoadAppearanceControls();
        FinishActionBox.ItemsSource = new[] { "Do nothing", "Close the app", "Sleep", "Hibernate", "Shut down" };
        FinishActionBox.SelectedIndex = 0;
        _downloads = new DownloadCoordinator();
        _downloads.BrotherMode = _settings.Current.BrotherMode;
        _downloads.BrotherModeStartedAt = DateTimeOffset.Now;
        _downloads.Limits = _settings.Current.Limits;
        _downloads.Extraction = _settings.Current.Extraction;
        _downloads.MachineResolver = id => _settings.Current.Machines.FirstOrDefault(machine => machine.Id == id);
        ApplyConnections();
        _downloads.Reconnector = _reconnector;
        _downloads.ExtractionFinished += (item, result) => Dispatcher.BeginInvoke(() =>
            FireEvent(DownloadManager.Core.Events.EventTrigger.ExtractionFinished, item, result.Success ? null : result.Message, result.Destination));
        if (_settings.Current.FinishedCleanup == FinishedCleanup.AtStartup)
            foreach (var finished in _downloads.Items.Where(item => item.State == DownloadState.Completed).ToArray()) _downloads.Remove(finished);
        _reconnector.StatusChanged += message => Dispatcher.BeginInvoke(() => Notify(message));
        _itemsView = CollectionViewSource.GetDefaultView(Items);
        _itemsView.Filter = MatchesCurrentFilter;
        GroupToggle.IsChecked = _settings.Current.GroupByPackage;
        ApplyGrouping();
        _groupingReady = true;
        _speedTimer.Tick += SpeedTimer_Tick;
        _speedTimer.Start();
        foreach (var item in Items) item.PropertyChanged += Item_PropertyChanged;
        Items.CollectionChanged += Items_CollectionChanged;
        _downloads.PersistenceFailed += Downloads_PersistenceFailed;
        _downloads.StartRestoredTransfers();
        _captureServer = new NativeCapturePipeServer(HandleBridgeMessageAsync);
        Loaded += MainWindow_Loaded;
        _startHidden = StartupRegistration.StartedMinimized && _settings.Current.StartMinimized;
        if (_startHidden)
        {
            ShowInTaskbar = false;
            ShowActivated = false;
            WindowState = WindowState.Minimized;
        }
        if (StartupRegistration.Apply(_settings.Current.StartWithWindows) is { } startupError) Notify(startupError, Notifications.NoticeKind.Warning);
        // Signing out or shutting down must never be blocked by the close protection.
        Application.Current.SessionEnding += (_, _) => _exiting = true;
        _tray = new TrayIcon(ShowFromTray, () => { ShowFromTray(); AddDownload_Click(this, new RoutedEventArgs()); },
            PauseAll, ResumeAll, () => BrotherMode_Click(this, new RoutedEventArgs()),
            () => _settings.Current.BrotherMode.Enabled, ExitApplication);
        _folderWatcher = new FolderWatcher((job, source) =>
        {
            var grabber = EnsureLinkGrabber();
            var count = grabber.AddCrawlJob(job, source);
            Notify($"Folder watch: {source} · {count} link{(count == 1 ? "" : "s")}" + (job.AutoStart || job.AutoConfirm ? " started." : " in the LinkGrabber."));
        }, Notify);
        _scheduleTimer.Tick += (_, _) => RunDueSchedule();
        _scheduleTimer.Start();
        _folderWatcher.Configure(_settings.Current.FolderWatchEnabled, _settings.Current.EffectiveFolderWatchPath);
        _clickNLoad = new DownloadManager.Core.ClickNLoad.ClickNLoadServer(
            batch => Dispatcher.InvokeAsync(() => ReceiveClickNLoad(batch)).Task,
            message => Dispatcher.BeginInvoke(() => Notify(message)));
        ConfigureClickNLoad();
        UpdateQueueSummary();
        UpdateBrotherButton();
        if (_downloads.PersistenceError is { } persistenceError) Notify(persistenceError, Notifications.NoticeKind.Error);
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        var freshInstall = _settings.Current.LastRunVersion is null;
        CelebrateInstallation();
        if (!_startHidden && !_settings.Current.SetupCompleted && (freshInstall || _settings.Current.SetupResumeStep > 0))
        {
            var wait = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(Motion.Enabled ? 2.2 : 0.2) };
            wait.Tick += (_, _) =>
            {
                wait.Stop();
                OpenSetupWizard(_settings.Current.SetupResumeStep);
            };
            wait.Start();
        }
        ProvenanceText.Text = Provenance.FrontLine;
        StartAttentionModes();
        AddSettingExplanations();
        Notifications.NotificationCenter.Instance.PropertyChanged += (_, _) => Dispatcher.BeginInvoke(UpdateNotificationBadge);
        UpdateNotificationBadge();
        AboutVersionText.Text = Provenance.FrontLine;
        _captureServer.Start();
        BridgeStatusText.Text = "Ready for browser requests";
        BridgeDot.Fill = (System.Windows.Media.Brush)FindResource("AccentBrush");
        Motion.Cascade(RailPanel, QueuePanel);
        StartAmbientMotion();
        Motion.Changed += (_, _) => Dispatcher.BeginInvoke(StartAmbientMotion);
        if (_startHidden)
        {
            // Started with Windows: stay in the notification area until the user opens the window.
            Hide();
            WindowState = WindowState.Normal;
            ShowInTaskbar = true;
            ShowActivated = true;
            return;
        }
        foreach (var item in Items.Where(item => item.State is not (DownloadState.Completed or DownloadState.Canceled)).ToArray())
            ShowProgressWindow(item);
    }

    /// <summary>Called when the app is started again while this copy is running.</summary>
    public void ShowFromOtherInstance()
    {
        ShowInTaskbar = true;
        ShowFromTray();
        Topmost = true;
        Topmost = false;
        Focus();
    }

    private void ShowFromTray()
    {
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }

    private void PauseAll()
    {
        foreach (var item in Items.Where(item => item.State is DownloadState.Downloading or DownloadState.Queued).ToArray())
            _downloads.Pause(item);
        Notify("Every running download is paused.");
    }

    private void ResumeAll()
    {
        foreach (var item in Items.Where(item => item.State == DownloadState.Paused).ToArray())
            _downloads.Resume(item);
        Notify("Paused downloads are resuming.");
    }

    private void HideToTray()
    {
        Hide();
        foreach (var window in _progressWindows.Values.ToArray()) window.Hide();
        if (_trayHintShown) return;
        _trayHintShown = true;
        _tray?.Notify("Still running", "Download Manager is in the notification area. Downloads keep going.");
    }

    private void ExitApplication()
    {
        _clickNLoad?.Stop();
        _exiting = true;
        Close();
    }

    private void AddDownload_Click(object sender, RoutedEventArgs e)
    {
        UrlBox.Focus();
        UrlBox.SelectAll();
        Motion.Entrance(UrlBar, 0, 8);
    }

    private void AddUrl_Click(object sender, RoutedEventArgs e)
    {
        var value = UrlBox.Text.Trim();
        if (!Uri.TryCreate(value, UriKind.Absolute, out var source) || source.Scheme is not ("http" or "https"))
        {
            Notify("Enter a direct HTTP or HTTPS download URL.");
            Motion.Shake(UrlBar);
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
            Notify("No queue item was added.");
            return false;
        }

        FileExistsPolicy? batch = null;
        if (ResolveExisting(dialog.Request, ref batch) is not { } request)
        {
            Notify("The download was skipped because the file already exists.");
            return false;
        }
        var item = _downloads.Enqueue(request);
        Motion.Ripple(MarkPulse, 1.9, 900);
        ShowProgressWindow(item);
        Notify(item.Request.NotBefore is { } later
            ? $"Added for {later.ToLocalTime():g}."
            : "Download added to the queue.");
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
            {
                item.PropertyChanged += Item_PropertyChanged;
                _freshItems.Add(item.Id);
            }
        if (e.OldItems is not null)
            foreach (DownloadItem item in e.OldItems)
                item.PropertyChanged -= Item_PropertyChanged;
        UpdateQueueSummary();
    }

    private void Item_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(DownloadItem.State)) return;
        if (sender is DownloadItem { State: DownloadState.Completed }) _completedThisSession = true;
        var changed = sender as DownloadItem;
        var newState = changed?.State;
        Dispatcher.BeginInvoke(() =>
        {
            if (changed is not null && newState is DownloadState.Completed or DownloadState.Failed) OnDownloadEnded(changed, newState.Value);
            if (newState is DownloadState.Downloading or DownloadState.Queued) _allFinishedFired = false;
            _itemsView.Refresh();
            UpdateQueueSummary();
            CheckFinished();
        });
    }

    private void Downloads_PersistenceFailed(string message)
    {
        Dispatcher.BeginInvoke(() => Notify(message));
    }

    private bool MatchesCurrentFilter(object value)
    {
        if (value is not DownloadItem item) return false;
        if (!_queueSearch.Matches(item.FileName, item.SourceHost, item.Destination, item.Category.ToString(), item.PackageName)) return false;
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
        if (_itemsView is null || QueueTitleText is null) return;
        _filter = filter;
        QueueTitleText.Text = title;
        _itemsView.Refresh();
        UpdateQueueSummary();
        Motion.Entrance(QueueGrid, 0, 10);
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
        if (!_queueSearch.IsEmpty)
            QueueSummaryText.Text = _queueSearch.Error ?? $"{_itemsView?.Cast<object>().Count() ?? 0} of {Items.Count} shown for this search · Esc clears it";
        AllCount.Text = Items.Count.ToString();
        ActiveCount.Text = active.ToString();
        CompletedCount.Text = completed.ToString();
        AttentionCount.Text = failed.ToString();
        AttentionBadge.Visibility = failed > 0 ? Visibility.Visible : Visibility.Collapsed;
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
            existing.Show();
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
        Notify(updated.Enabled ? "Brother Mode is active." : "Brother Mode is off.");
    }

    private void BrotherModeSettings_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new BrotherModeDialog(_settings.Current.BrotherMode) { Owner = this };
        if (dialog.ShowDialog() != true || dialog.UpdatedSettings is null) return;
        var wasEnabled = _settings.Current.BrotherMode.Enabled;
        if (!wasEnabled && dialog.UpdatedSettings.Enabled) _downloads.BrotherModeStartedAt = DateTimeOffset.Now;
        ApplyBrotherSettings(dialog.UpdatedSettings);
        Notify("Brother Mode settings saved.", Notifications.NoticeKind.Success);
    }

    private void ApplyBrotherSettings(BrotherModeSettings settings)
    {
        _downloads.BrotherMode = settings;
        _settings.Save(_settings.Current with { BrotherMode = settings });
        UpdateBrotherButton();
    }

    private void UpdateBrotherButton()
    {
        var enabled = _settings.Current.BrotherMode.Enabled;
        BrotherModeButton.Content = enabled ? "Brother is mad · On" : "Brother is mad";
        BrotherStateText.Text = enabled ? "Active" : "Off";
        BrotherStateText.Foreground = (System.Windows.Media.Brush)FindResource(enabled ? "WarmBrush" : "MutedBrush");
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (!_exiting)
        {
            e.Cancel = true;
            if (_settings.Current.CloseToTray)
            {
                HideToTray();
                return;
            }
            var running = Items.Count(item => item.State is DownloadState.Downloading or DownloadState.Queued);
            var guard = new CloseGuardDialog(running) { Owner = this };
            if (guard.ShowDialog() != true) return;
            if (guard.AlwaysMinimize && guard.Choice == CloseChoice.MinimizeToTray)
            {
                _settings.Save(_settings.Current with { CloseToTray = true });
                LoadAppearanceControls();
            }
            if (guard.Choice == CloseChoice.MinimizeToTray)
            {
                HideToTray();
                return;
            }
            _exiting = true;
            Dispatcher.BeginInvoke(Close);
            return;
        }
        _tray?.Dispose();
        _tray = null;
        _folderWatcher?.Dispose();
        _scheduleTimer.Stop();
        if (_grabber is not null)
        {
            _grabber.AllowClose = true;
            _grabber.Close();
        }
        _captureServer.Dispose();
        _downloads.Dispose();
    }

    private void QueueSearch_Changed(object sender, RoutedEventArgs e)
    {
        if (QueueSearchBox is null || QueueRegexToggle is null || _itemsView is null) return;
        _queueSearch = SearchMatcher.Create(QueueSearchBox.Text, QueueRegexToggle.IsChecked == true);
        _itemsView.Refresh();
        UpdateQueueSummary();
    }

    private void SettingsSearch_Changed(object sender, RoutedEventArgs e)
    {
        var search = SearchMatcher.Create(SettingsSearchBox.Text, SettingsRegexToggle.IsChecked == true);
        SettingsSearchEmpty.Text = search.Error ?? "Nothing matches. Try fewer words.";
        bool Explained(string section, bool matched) =>
            matched || (SettingExplanations.BySection.TryGetValue(section, out var explanation) && search.Matches(explanation.AllText));
        var accent = Explained("AccentSection", search.Matches("accent colour color teal sky amber coral theme"));
        var motion = Explained("MotionSection", search.Matches("motion animations transitions reduce movement"));
        var attention = Explained("AttentionSection", search.Matches("attention adhd focus low stimulation calm time awareness one thing next action momentum reminder"));
        AttentionSection.Visibility = attention ? Visibility.Visible : Visibility.Collapsed;
        var startup = Explained("StartupSection", search.Matches("startup start with windows minimized tray notification area close protection exit"));
        StartupSection.Visibility = startup ? Visibility.Visible : Visibility.Collapsed;
        var downloads = Explained("DownloadsSection", search.Matches("downloads at the same time parallel chunks connections per host global speed limit"));
        DownloadsSection.Visibility = downloads ? Visibility.Visible : Visibility.Collapsed;
        var extract = Explained("ExtractionSection", search.Matches("extract archives unpack zip 7z rar tar gzip password delete subfolder"));
        ExtractionSection.Visibility = extract ? Visibility.Visible : Visibility.Collapsed;
        var exists = Explained("FileExistsSection", search.Matches("file exists already overwrite keep both skip rename ask"));
        FileExistsSection.Visibility = exists ? Visibility.Visible : Visibility.Collapsed;
        var scheduler = Explained("SchedulerSection", search.Matches("scheduler schedule time daily weekly start pause speed limit"));
        SchedulerSection.Visibility = scheduler ? Visibility.Visible : Visibility.Collapsed;
        var eventActions = Explained("EventActionsSection", search.Matches("event actions scripter run program notify notification open folder finished failed package extracted cleanup remove finished"));
        EventActionsSection.Visibility = eventActions ? Visibility.Visible : Visibility.Collapsed;
        var clickNLoad = Explained("ClickNLoadSection", search.Matches("click'n'load click and load cnl 9666 websites links jdownloader"));
        ClickNLoadSection.Visibility = clickNLoad ? Visibility.Visible : Visibility.Collapsed;
        var watch = Explained("FolderWatchSection", search.Matches("folder watch crawljob jobs folderwatch added"));
        FolderWatchSection.Visibility = watch ? Visibility.Visible : Visibility.Collapsed;
        var filters = Explained("FiltersSection", search.Matches("linkgrabber filters rules skip sample sfv nfo regex size unchecked"));
        FiltersSection.Visibility = filters ? Visibility.Visible : Visibility.Collapsed;
        AccentSection.Visibility = accent ? Visibility.Visible : Visibility.Collapsed;
        MotionSection.Visibility = motion ? Visibility.Visible : Visibility.Collapsed;
        SettingsSearchEmpty.Visibility = attention || accent || motion || startup || downloads || extract || watch || clickNLoad || eventActions || filters || exists || scheduler ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>Puts an info button with the plain-language explanation beside every settings heading.</summary>
    private void AddSettingExplanations()
    {
        var eyebrow = (Style)FindResource("Eyebrow");
        foreach (var (section, explanation) in SettingExplanations.BySection)
        {
            if (FindName(section) is not Panel panel) continue;
            var heading = Descendants(panel).OfType<TextBlock>().FirstOrDefault(text => ReferenceEquals(text.Style, eyebrow));
            if (heading is null) continue;
            var lines = new List<(string, string)> { ("What it does", explanation.What), ("Default", explanation.Default), ("Example", explanation.Example) };
            if (explanation.Caution is { } caution) lines.Add(("Watch out", caution));
            InfoTip.AddBeside(heading, explanation.Title, lines);
        }
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        var count = System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);
        if (count == 0 && root is FrameworkElement element)
        {
            // Not rendered yet (the settings overlay starts hidden): walk the logical tree instead.
            foreach (var child in LogicalTreeHelper.GetChildren(element).OfType<DependencyObject>())
            {
                yield return child;
                foreach (var nested in Descendants(child)) yield return nested;
            }
            yield break;
        }
        for (var index = 0; index < count; index++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, index);
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }

    // Attention modes

    private readonly DateTimeOffset _openedAt = DateTimeOffset.Now;
    private DateTimeOffset _lastChange = DateTimeOffset.Now;
    private DateTimeOffset _lastProgress = DateTimeOffset.Now;
    private System.Windows.Threading.DispatcherTimer? _attentionTimer;
    private Style? _plainRowStyle;

    private void StartAttentionModes()
    {
        _plainRowStyle = QueueGrid.RowStyle;
        Items.CollectionChanged += (_, _) => _lastChange = DateTimeOffset.Now;
        QueueGrid.SelectionChanged += (_, _) => ApplyFocus();
        RailPanel.MouseEnter += (_, _) => ApplyFocus();
        RailPanel.MouseLeave += (_, _) => ApplyFocus();
        _attentionTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _attentionTimer.Tick += (_, _) => AttentionTick();
        _attentionTimer.Start();
        ApplyAttentionModes();
    }

    private void ApplyAttentionModes()
    {
        var modes = _settings.Current.Attention;
        Motion.SetLowStimulation(modes.LowStimulation);
        NextActionBar.Visibility = modes.OneThing ? Visibility.Visible : Visibility.Collapsed;
        NextActionText.Text = string.IsNullOrWhiteSpace(modes.NextAction) ? "Not chosen yet" : modes.NextAction;
        ApplyFocus();
        AttentionTick();
    }

    /// <summary>Focus dims the side rail and the rows that are not selected; pointing at them brings them back to full strength.</summary>
    private void ApplyFocus()
    {
        var on = _settings.Current.Attention.Focus;
        RailPanel.Opacity = on && !RailPanel.IsMouseOver ? 0.45 : 1;
        if (!on)
        {
            QueueGrid.RowStyle = _plainRowStyle;
            return;
        }
        var style = new Style(typeof(DataGridRow), _plainRowStyle);
        style.Setters.Add(new Setter(OpacityProperty, 0.55));
        var selected = new Trigger { Property = DataGridRow.IsSelectedProperty, Value = true };
        selected.Setters.Add(new Setter(OpacityProperty, 1.0));
        var hover = new Trigger { Property = IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(OpacityProperty, 1.0));
        style.Triggers.Add(selected);
        style.Triggers.Add(hover);
        QueueGrid.RowStyle = QueueGrid.SelectedItem is null ? _plainRowStyle : style;
    }

    private void AttentionTick()
    {
        var modes = _settings.Current.Attention;
        var now = DateTimeOffset.Now;
        if (Items.Any(item => item.State == DownloadState.Downloading)) _lastProgress = now;
        FooterHint.Text = modes.TimeAwareness
            ? $"Open {Span(now - _openedAt)} · last change {Span(now - _lastChange)} ago"
            : "Close a progress window to hide it; the transfer keeps running.";
        if (!modes.Momentum || (modes.MomentumSnoozedUntil is { } until && until > now)) return;
        var waiting = Items.Count(item => item.State is DownloadState.Paused or DownloadState.Queued or DownloadState.Failed);
        if (waiting == 0 || now - _lastProgress < TimeSpan.FromMinutes(Math.Max(5, modes.MomentumMinutes))) return;
        // Said once, then quiet for an hour.
        _settings.Save(_settings.Current with { Attention = modes with { MomentumSnoozedUntil = now.AddHours(1) } });
        Notify($"Nothing has downloaded for {Span(now - _lastProgress)}. {waiting} download{(waiting == 1 ? " is" : "s are")} waiting. This reminder stays quiet for an hour.");
    }

    private static string Span(TimeSpan span) => span.TotalMinutes < 1
        ? "under a minute"
        : span.TotalHours < 1 ? $"{(int)span.TotalMinutes} min" : $"{(int)span.TotalHours} h {span.Minutes} min";

    private void Attention_Changed(object sender, RoutedEventArgs e)
    {
        if (_applyingSettings) return;
        var modes = _settings.Current.Attention with
        {
            Focus = FocusModeSwitch.IsChecked == true,
            LowStimulation = LowStimulationSwitch.IsChecked == true,
            TimeAwareness = TimeAwarenessSwitch.IsChecked == true,
            OneThing = OneThingSwitch.IsChecked == true,
            Momentum = MomentumSwitch.IsChecked == true
        };
        _settings.Save(_settings.Current with { Attention = modes });
        ApplyAttentionModes();
    }

    private void EditNextAction_Click(object sender, RoutedEventArgs e) => EditNextAction();

    private void EditNextAction()
    {
        var dialog = new TextPromptDialog("Next action", "One thing to do next. It stays here until you change it.",
            _settings.Current.Attention.NextAction ?? string.Empty, "Save", value => value.Length > 200 ? "Keep it under 200 characters." : null) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        _settings.Save(_settings.Current with { Attention = _settings.Current.Attention with { NextAction = dialog.Value.Trim() } });
        ApplyAttentionModes();
    }

    private void ToggleAttention(Func<AttentionModes, AttentionModes> change)
    {
        _settings.Save(_settings.Current with { Attention = change(_settings.Current.Attention) });
        LoadAppearanceControls();
        ApplyAttentionModes();
    }

    private void QueueGrid_LoadingRow(object? sender, DataGridRowEventArgs e)
    {
        if (e.Row.Item is DownloadItem item && _freshItems.Remove(item.Id))
            Motion.Entrance(e.Row, 0, 24);
    }

    private void StartAmbientMotion()
    {
        Motion.Ripple(BridgePulse, 2.6, 1800, forever: true);
        Motion.Ripple(EmptyRing, 1.5, 2400, forever: true);
    }

    private void Notify(string message) => Notify(message, Notifications.NoticeKind.Info);

    /// <summary>
    /// Shows a toast and keeps the message in the notification history. Information and success toasts fade after a few
    /// seconds; warnings and problems stay until dismissed.
    /// </summary>
    private void Notify(string message, Notifications.NoticeKind kind)
    {
        FooterText.Text = message;
        _lastChange = DateTimeOffset.Now;
        var notice = Notifications.NotificationCenter.Instance.Add(message, kind);
        // Low stimulation keeps every message in the history but pops up only warnings and problems.
        if (_settings.Current.Attention.LowStimulation && !notice.Persistent) return;
        var tone = (System.Windows.Media.Brush)FindResource(kind switch
        {
            Notifications.NoticeKind.Error => "WarmBrush",
            Notifications.NoticeKind.Warning => "WarmBrush",
            Notifications.NoticeKind.Success => "AccentBrush",
            _ => "MutedBrush"
        });
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var glyph = new TextBlock { Text = notice.Glyph, Style = (Style)FindResource("Icon"), Foreground = tone, FontSize = 14, Margin = new Thickness(0, 1, 10, 0), VerticalAlignment = VerticalAlignment.Top };
        var text = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, Foreground = (System.Windows.Media.Brush)FindResource("InkBrush"), FontSize = 13 };
        Grid.SetColumn(text, 1);
        row.Children.Add(glyph);
        row.Children.Add(text);
        var toast = new Border
        {
            Style = (Style)FindResource("GlassPanel"),
            Background = (System.Windows.Media.Brush)FindResource("PopupBrush"),
            BorderBrush = notice.Persistent ? tone : null,
            Padding = new Thickness(16, 12, 10, 12),
            Margin = new Thickness(0, 8, 0, 0),
            Child = row
        };
        void Close() => Motion.FadeOut(toast, () => ToastHost.Children.Remove(toast));
        if (notice.Persistent)
        {
            var dismiss = new Button { Focusable = true, Content = "\uE711", Style = (Style)FindResource("CaptionButton"), Height = 28, Width = 32, Margin = new Thickness(8, -4, 0, 0), VerticalAlignment = VerticalAlignment.Top };
            System.Windows.Automation.AutomationProperties.SetName(dismiss, "Dismiss this message");
            dismiss.Click += (_, _) => { notice.Read = true; Close(); };
            Grid.SetColumn(dismiss, 2);
            row.Children.Add(dismiss);
        }
        System.Windows.Automation.AutomationProperties.SetLiveSetting(toast,
            notice.Persistent ? System.Windows.Automation.AutomationLiveSetting.Assertive : System.Windows.Automation.AutomationLiveSetting.Polite);
        ToastHost.Children.Add(toast);
        while (ToastHost.Children.Count > 4) ToastHost.Children.RemoveAt(0);
        Motion.Entrance(toast, 0, 20);
        if (notice.Persistent) return;
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(4.5) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            Close();
        };
        timer.Start();
    }

    private void Notifications_Click(object sender, RoutedEventArgs e) => OpenNotifications();

    private void OpenNotifications()
    {
        CloseOverlays();
        new Notifications.NotificationsWindow { Owner = this }.Show();
    }

    private void UpdateNotificationBadge()
    {
        var unread = Notifications.NotificationCenter.Instance.UnreadCount;
        NotificationBadge.Visibility = unread > 0 ? Visibility.Visible : Visibility.Collapsed;
        NotificationBadgeText.Text = unread > 99 ? "99+" : unread.ToString();
        System.Windows.Automation.AutomationProperties.SetName(NotificationsButton, unread > 0 ? $"Notifications, {unread} unread" : "Notifications");
    }

    // Appearance settings

    private void LoadAppearanceControls()
    {
        _applyingSettings = true;
        MotionSwitch.IsChecked = _settings.Current.MotionEnabled;
        var attention = _settings.Current.Attention;
        FocusModeSwitch.IsChecked = attention.Focus;
        LowStimulationSwitch.IsChecked = attention.LowStimulation;
        TimeAwarenessSwitch.IsChecked = attention.TimeAwareness;
        OneThingSwitch.IsChecked = attention.OneThing;
        MomentumSwitch.IsChecked = attention.Momentum;
        StartWithWindowsSwitch.IsChecked = _settings.Current.StartWithWindows;
        StartMinimizedSwitch.IsChecked = _settings.Current.StartMinimized;
        CloseToTraySwitch.IsChecked = _settings.Current.CloseToTray;
        var limits = _settings.Current.Limits;
        ParallelBox.Text = limits.MaxParallelDownloads.ToString();
        ChunksBox.Text = limits.ChunksPerFile.ToString();
        PerHostBox.Text = limits.MaxParallelPerHost.ToString();
        GlobalLimitSwitch.IsChecked = limits.GlobalSpeedLimitBytesPerSecond > 0;
        GlobalLimitBox.Text = limits.GlobalSpeedLimitBytesPerSecond > 0
            ? (limits.GlobalSpeedLimitBytesPerSecond / 1048576d).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) : "10";
        var extraction = _settings.Current.Extraction;
        ExtractSwitch.IsChecked = extraction.Enabled;
        ExtractSubfolderSwitch.IsChecked = extraction.ExtractIntoSubfolder;
        ExtractDeleteSwitch.IsChecked = extraction.DeleteArchivesAfterExtraction;
        PasswordsBox.Text = string.Join(Environment.NewLine, extraction.Passwords);
        FolderWatchSwitch.IsChecked = _settings.Current.FolderWatchEnabled;
        ClickNLoadSwitch.IsChecked = _settings.Current.ClickNLoadEnabled;
        FolderWatchBox.Text = _settings.Current.EffectiveFolderWatchPath;
        _filterRows.Clear();
        foreach (var rule in _settings.Current.LinkFilters) _filterRows.Add(FilterRuleRow.From(rule));
        FilterList.ItemsSource = _filterRows;
        FileExistsBox.ItemsSource ??= new[] { "Ask", "Overwrite", "Keep both", "Skip" };
        FileExistsBox.SelectedIndex = (int)_settings.Current.FileExists;
        _scheduleRows.Clear();
        foreach (var entry in _settings.Current.Schedule) _scheduleRows.Add(SchedulerRow.From(entry));
        ScheduleList.ItemsSource = _scheduleRows;
        UpdateScheduleNext();
        UpdatePasswordSummary();
        var accent = _settings.Current.AccentHex;
        foreach (var swatch in new[] { AccentTeal, AccentSky, AccentAmber, AccentCoral })
            swatch.IsChecked = string.Equals(swatch.Tag as string, accent, StringComparison.OrdinalIgnoreCase);
        _applyingSettings = false;
    }

    private void Accent_Checked(object sender, RoutedEventArgs e)
    {
        if (_applyingSettings || sender is not RadioButton { Tag: string hex }) return;
        WindowFrame.ApplyAccent(hex);
        _settings.Save(_settings.Current with { AccentHex = hex });
        _itemsView?.Refresh();
    }

    private void MotionSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_applyingSettings) return;
        var enabled = MotionSwitch.IsChecked == true;
        Motion.SetUserEnabled(enabled);
        _settings.Save(_settings.Current with { MotionEnabled = enabled });
        Notify(enabled ? "Animations are on." : "Animations are off.");
    }

    private void StartupSwitch_Changed(object sender, RoutedEventArgs e)
    {
        if (_applyingSettings) return;
        var updated = _settings.Current with
        {
            StartWithWindows = StartWithWindowsSwitch.IsChecked == true,
            StartMinimized = StartMinimizedSwitch.IsChecked == true,
            CloseToTray = CloseToTraySwitch.IsChecked == true
        };
        _settings.Save(updated);
        if (StartupRegistration.Apply(updated.StartWithWindows) is { } error) Notify(error, Notifications.NoticeKind.Warning);
    }

    private void Limits_Changed(object sender, RoutedEventArgs e)
    {
        if (_applyingSettings || GlobalLimitBox is null || PerHostBox is null || ChunksBox is null || ParallelBox is null) return;
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        if (!int.TryParse(ParallelBox.Text, out var parallel) || parallel is < 1 or > 20 ||
            !int.TryParse(ChunksBox.Text, out var chunks) || chunks is < 1 or > 20 ||
            !int.TryParse(PerHostBox.Text, out var perHost) || perHost is < 0 or > 20)
        {
            LimitsStatus.Text = "Use whole numbers: 1 to 20 downloads and chunks, 0 to 20 per host.";
            return;
        }
        long global = 0;
        if (GlobalLimitSwitch.IsChecked == true)
        {
            if (!double.TryParse(GlobalLimitBox.Text, System.Globalization.NumberStyles.AllowDecimalPoint, culture, out var mib) || mib < 0.01)
            {
                LimitsStatus.Text = "Enter a global speed of at least 0.01 MiB/s.";
                return;
            }
            global = (long)Math.Round(mib * 1048576);
        }
        var limits = new DownloadLimits { MaxParallelDownloads = parallel, ChunksPerFile = chunks, MaxParallelPerHost = perHost, GlobalSpeedLimitBytesPerSecond = global };
        _settings.Save(_settings.Current with { Limits = limits });
        _downloads.Limits = limits;
        LimitsStatus.Text = $"Saved. At most {parallel * chunks} connections at once.";
    }

    private void Extraction_Changed(object sender, RoutedEventArgs e)
    {
        if (_applyingSettings || PasswordsBox is null) return;
        var extraction = new DownloadManager.Core.Extraction.ExtractionSettings
        {
            Enabled = ExtractSwitch.IsChecked == true,
            ExtractIntoSubfolder = ExtractSubfolderSwitch.IsChecked == true,
            DeleteArchivesAfterExtraction = ExtractDeleteSwitch.IsChecked == true,
            Passwords = PasswordsBox.Text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None)
                .Select(line => line.Trim()).Where(line => line.Length > 0).Distinct(StringComparer.Ordinal).ToArray()
        };
        _settings.Save(_settings.Current with { Extraction = extraction });
        _downloads.Extraction = extraction;
        UpdatePasswordSummary();
    }

    private DownloadManager.Core.ClickNLoad.ClickNLoadServer? _clickNLoad;

    private void ConfigureClickNLoad()
    {
        if (_clickNLoad is null) return;
        if (!_settings.Current.ClickNLoadEnabled)
        {
            _clickNLoad.Stop();
            ClickNLoadStatus.Text = "Off. Click'n'Load buttons on websites will not reach this app.";
            return;
        }
        ClickNLoadStatus.Text = _clickNLoad.Start(out var reason)
            ? $"Listening on 127.0.0.1:{DownloadManager.Core.ClickNLoad.ClickNLoadServer.Port}."
            : reason ?? "The listener could not start.";
    }

    /// <summary>Links a website sent with Click'n'Load join the LinkGrabber as one package for review.</summary>
    private void ReceiveClickNLoad(DownloadManager.Core.ClickNLoad.ClickNLoadBatch batch)
    {
        var job = new DownloadManager.Core.LinkGrabber.CrawlJob
        {
            Text = string.Join("\n", batch.Links.Select(link => link.AbsoluteUri)),
            PackageName = batch.PackageName,
            ExtractPasswords = batch.Passwords
        };
        var source = batch.Source is { } page && Uri.TryCreate(page, UriKind.Absolute, out var uri) ? uri.Host : "a website";
        var grabber = OpenLinkGrabber();
        var count = grabber.AddCrawlJob(job, $"Click'n'Load from {source}");
        Notify($"Click'n'Load: {source} sent {count} link{(count == 1 ? "" : "s")} to the LinkGrabber.");
    }

    private void ClickNLoad_Changed(object sender, RoutedEventArgs e)
    {
        if (_applyingSettings || ClickNLoadSwitch is null) return;
        _settings.Save(_settings.Current with { ClickNLoadEnabled = ClickNLoadSwitch.IsChecked == true });
        ConfigureClickNLoad();
    }

    private void FolderWatch_Changed(object sender, RoutedEventArgs e)
    {
        if (_applyingSettings || FolderWatchBox is null) return;
        var path = FolderWatchBox.Text.Trim();
        var updated = _settings.Current with
        {
            FolderWatchEnabled = FolderWatchSwitch.IsChecked == true,
            FolderWatchPath = string.Equals(path, _settings.Current.EffectiveFolderWatchPath, StringComparison.OrdinalIgnoreCase) && _settings.Current.FolderWatchPath is null ? null : path
        };
        _settings.Save(updated);
        _folderWatcher?.Configure(updated.FolderWatchEnabled, updated.EffectiveFolderWatchPath);
    }

    private void BrowseFolderWatch_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "Choose the folder to watch for .crawljob files" };
        if (dialog.ShowDialog(this) != true) return;
        FolderWatchBox.Text = dialog.FolderName;
        FolderWatch_Changed(sender, e);
    }

    private void AddFilter_Click(object sender, RoutedEventArgs e) => _filterRows.Add(new FilterRuleRow { Name = $"Filter {_filterRows.Count + 1}" });

    private void FilterPreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string tag } && int.TryParse(tag, out var index) && index < DownloadManager.Core.LinkGrabber.LinkFilterRule.Presets.Count)
            _filterRows.Add(FilterRuleRow.From(DownloadManager.Core.LinkGrabber.LinkFilterRule.Presets[index]));
        FiltersStatus.Text = "Preset added. Choose Save filters to use it.";
    }

    private void RemoveFilter_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: FilterRuleRow row }) _filterRows.Remove(row);
    }

    private void SaveFilters_Click(object sender, RoutedEventArgs e)
    {
        var rules = new List<DownloadManager.Core.LinkGrabber.LinkFilterRule>();
        foreach (var row in _filterRows)
        {
            if (row.TryBuild(out var problem) is not { } rule)
            {
                FiltersStatus.Text = problem;
                return;
            }
            rules.Add(rule);
        }
        _settings.Save(_settings.Current with { LinkFilters = rules });
        FiltersStatus.Text = rules.Count == 1 ? "1 filter saved." : $"{rules.Count} filters saved.";
    }

    private void ShowPasswords_Changed(object sender, RoutedEventArgs e) =>
        PasswordsBox.Visibility = ShowPasswordsToggle.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;

    private void UpdatePasswordSummary()
    {
        var count = _settings.Current.Extraction.Passwords.Count;
        PasswordSummary.Text = count switch { 0 => "No saved archive passwords", 1 => "1 saved archive password", _ => $"{count} saved archive passwords" };
    }

    // Overlays

    private void OpenSettings_Click(object sender, RoutedEventArgs e) => ShowOverlay(SettingsOverlay, SettingsCard, MotionSwitch);

    private void OpenPalette_Click(object sender, RoutedEventArgs e) => OpenPalette();

    private void OpenPalette()
    {
        PaletteBox.Text = string.Empty;
        RefreshPalette();
        ShowOverlay(PaletteOverlay, PaletteCard, PaletteBox);
    }

    private void ShowOverlay(Grid overlay, Border card, IInputElement focusTarget)
    {
        CloseOverlays();
        overlay.Visibility = Visibility.Visible;
        Motion.Entrance(card, 0, -14);
        Dispatcher.BeginInvoke(() => Keyboard.Focus(focusTarget), System.Windows.Threading.DispatcherPriority.Input);
    }

    private void CloseOverlays()
    {
        PaletteOverlay.Visibility = Visibility.Collapsed;
        SettingsOverlay.Visibility = Visibility.Collapsed;
    }

    private void CloseOverlays_Click(object sender, RoutedEventArgs e) => CloseOverlays();

    private void Overlay_MouseDown(object sender, MouseButtonEventArgs e) => CloseOverlays();

    private void Card_MouseDown(object sender, MouseButtonEventArgs e) => e.Handled = true;

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift))
        {
            OpenPalette();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && (PaletteOverlay.IsVisible || SettingsOverlay.IsVisible))
        {
            CloseOverlays();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && QueueSearchBox.IsKeyboardFocusWithin && QueueSearchBox.Text.Length > 0)
        {
            QueueSearchBox.Clear();
            e.Handled = true;
        }
    }

    // Command palette

    private IEnumerable<PaletteEntry> PaletteEntries()
    {
        yield return new("\uE710", "Add a download", "Focus the URL field", "", () => AddDownload_Click(this, new RoutedEventArgs()));
        yield return new("\uE8FD", "Show all downloads", "Queue filter", "", () => NavAll.IsChecked = true);
        yield return new("\uE895", "Show downloads in progress", "Queue filter", "", () => NavActive.IsChecked = true);
        yield return new("\uE930", "Show completed downloads", "Queue filter", "", () => NavCompleted.IsChecked = true);
        yield return new("\uE7BA", "Show downloads that need attention", "Queue filter", "", () => NavAttention.IsChecked = true);
        yield return new("\uE769", "Pause the selected download", "Transfer", "", () => PauseSelected_Click(this, new RoutedEventArgs()));
        yield return new("\uE768", "Resume the selected download", "Transfer", "", () => ResumeSelected_Click(this, new RoutedEventArgs()));
        yield return new("\uE711", "Cancel the selected download", "Transfer", "", () => CancelSelected_Click(this, new RoutedEventArgs()));
        yield return new("\uE7E8", _settings.Current.BrotherMode.Enabled ? "Turn Brother Mode off" : "Turn Brother Mode on", "Brother Mode", "", () => BrotherMode_Click(this, new RoutedEventArgs()));
        yield return new("\uE9E9", "Tune Brother Mode limits", "Brother Mode", "", () => BrotherModeSettings_Click(this, new RoutedEventArgs()));
        yield return new("\uE968", "Manage download machines", "Docker, Ubuntu, Debian, Windows 11 and Windows Server machines", "", OpenMachines);
        yield return new("\uE71B", "Open the LinkGrabber", "Collect links from text or the clipboard", "", () => OpenLinkGrabber());
        yield return new("\uE81C", "View the changelog", "Help · Every version with its changes and commit IDs", "", OpenChangelog);
        yield return new("\uE7BE", "Take a tour", "Help · A guided walk through the main window", "", StartTour);
        yield return new("\uE8B7", "Run setup again", "Help · Download folder, browser extension, startup and speed", "", () => OpenSetupWizard());
        yield return new("\uE81C", "Open the settings history", "Settings · Every change, with restore", "", OpenSettingsHistory);
        yield return new("\uEDE1", "Export settings", "Settings · Save them to a file", "", () => ExportSettings());
        yield return new("\uE8B5", "Import settings", "Settings · Load them from an exported file", "", () => ImportSettings(ImportSettingsButton));
        yield return new("\uEA8F", "Open notifications", "Help · Every message the app has shown", "", OpenNotifications);
        yield return new("\uE945", "Edit event actions", "Run a program, notify or open the folder when downloads finish", "", OpenEventActions);
        yield return new("\uE774", "Install the browser extension", "Quick setup for Chrome, Edge or Brave", "", InstallExtension);
        yield return new("\uE77B", "Manage accounts", "Sign in to hosts with a password, token, cookie or header", "", OpenAccounts);
        yield return new("\uE968", "Set up proxies", "HTTP and SOCKS proxies, with the hosts each one is used for", "", OpenAccounts);
        yield return new("\uE895", "Reconnect now", "Ask the router for a new internet address", "", ReconnectNow);
        yield return new("\uE7B8", "Edit Packagizer rules", "Set the folder, package, name and priority of links as they arrive", "", () => OpenLinkGrabber().OpenPackagizer());
        yield return new("\uE8A5", "Open the link file studio", "Build .crawljob files, link lists, web pages and shortcuts", "", () => OpenStudio());
        yield return new("\uE74D", "Delete the selected download from disk", "Transfer · Behind the super confirmation; files go to the Recycle Bin", "", () => DeleteFromDisk(QueueGrid));
        yield return new("\uE721", "Search downloads", "Queue search", "", () => QueueSearchBox.Focus());
        yield return new("\uE713", "Open settings", "Settings", "", () => ShowOverlay(SettingsOverlay, SettingsCard, MotionSwitch));
        var attention = _settings.Current.Attention;
        yield return new("\uE7B3", attention.Focus ? "Turn Focus mode off" : "Turn Focus mode on", "Attention modes", "", () => ToggleAttention(m => m with { Focus = !m.Focus }));
        yield return new("\uE7B3", attention.LowStimulation ? "Turn Low stimulation off" : "Turn Low stimulation on", "Attention modes", "", () => ToggleAttention(m => m with { LowStimulation = !m.LowStimulation }));
        yield return new("\uE916", attention.TimeAwareness ? "Turn Time awareness off" : "Turn Time awareness on", "Attention modes", "", () => ToggleAttention(m => m with { TimeAwareness = !m.TimeAwareness }));
        yield return new("\uE7B3", attention.OneThing ? "Turn One thing at a time off" : "Turn One thing at a time on", "Attention modes", "", () => ToggleAttention(m => m with { OneThing = !m.OneThing }));
        yield return new("\uE70F", "Set the next action", "Attention modes · One thing at a time", "", EditNextAction);
        yield return new("\uE7B3", attention.Momentum ? "Turn Momentum off" : "Turn Momentum on", "Attention modes", "", () => ToggleAttention(m => m with { Momentum = !m.Momentum }));
        yield return new("\uE916", Motion.UserEnabled ? "Turn animations off" : "Turn animations on", "Settings · Motion", "", () => MotionSwitch.IsChecked = !Motion.UserEnabled);
        foreach (var swatch in new[] { AccentTeal, AccentSky, AccentAmber, AccentCoral })
        {
            var target = swatch;
            yield return new("\uE790", $"Use the {System.Windows.Automation.AutomationProperties.GetName(target).ToLowerInvariant()}", "Settings · Accent", "", () => target.IsChecked = true);
        }
        foreach (var item in Items)
        {
            var download = item;
            yield return new("\uE896", download.FileName, $"Download · {download.SourceHost} · {download.State}", "", () => OpenProgress(download));
        }
    }

    private void RefreshPalette()
    {
        var query = PaletteBox.Text.Trim();
        Func<string, bool> matches = _ => true;
        PaletteStatus.Text = "Enter runs the highlighted item · Esc closes · .* switches to a regular expression";
        if (query.Length > 0)
        {
            if (RegexToggle.IsChecked == true)
            {
                try
                {
                    var pattern = new Regex(query, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(200));
                    matches = text => pattern.IsMatch(text);
                }
                catch (ArgumentException exception)
                {
                    PaletteStatus.Text = $"That pattern is not valid: {exception.Message}";
                    PaletteList.ItemsSource = Array.Empty<PaletteEntry>();
                    return;
                }
            }
            else
            {
                matches = text => text.Contains(query, StringComparison.OrdinalIgnoreCase);
            }
        }

        var results = new List<PaletteEntry>();
        foreach (var entry in PaletteEntries())
        {
            try
            {
                if (matches(entry.Title) || matches(entry.Hint)) results.Add(entry);
            }
            catch (RegexMatchTimeoutException)
            {
                PaletteStatus.Text = "That pattern took too long to run. Try a simpler expression.";
                break;
            }
        }
        PaletteList.ItemsSource = results;
        if (results.Count > 0) PaletteList.SelectedIndex = 0;
        else if (query.Length > 0 && PaletteStatus.Text.StartsWith("Enter", StringComparison.Ordinal))
            PaletteStatus.Text = "Nothing matches. Try fewer words.";
    }

    private void PaletteBox_TextChanged(object sender, TextChangedEventArgs e) => RefreshPalette();

    private void RegexToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (PaletteBox is null) return;
        RefreshPalette();
        PaletteBox.Focus();
    }

    private void PaletteBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var count = PaletteList.Items.Count;
        switch (e.Key)
        {
            case Key.Down when count > 0:
                PaletteList.SelectedIndex = (PaletteList.SelectedIndex + 1) % count;
                PaletteList.ScrollIntoView(PaletteList.SelectedItem);
                e.Handled = true;
                break;
            case Key.Up when count > 0:
                PaletteList.SelectedIndex = (PaletteList.SelectedIndex - 1 + count) % count;
                PaletteList.ScrollIntoView(PaletteList.SelectedItem);
                e.Handled = true;
                break;
            case Key.Enter:
                RunSelectedPaletteEntry();
                e.Handled = true;
                break;
        }
    }

    private void PaletteList_DoubleClick(object sender, MouseButtonEventArgs e) => RunSelectedPaletteEntry();

    private void RunSelectedPaletteEntry()
    {
        if (PaletteList.SelectedItem is not PaletteEntry entry) return;
        CloseOverlays();
        entry.Run();
    }

    private void OpenProgress(DownloadItem item)
    {
        if (_progressWindows.TryGetValue(item.Id, out var existing))
        {
            existing.Show();
            existing.Activate();
            return;
        }
        ShowProgressWindow(item);
    }

    private void OpenLinkGrabber_Click(object sender, RoutedEventArgs e) => OpenLinkGrabber();

    private LinkGrabberWindow OpenLinkGrabber()
    {
        var grabber = EnsureLinkGrabber();
        grabber.Show();
        grabber.Activate();
        return grabber;
    }

    /// <summary>Creates the LinkGrabber window if needed without showing it.</summary>
    private LinkGrabberWindow EnsureLinkGrabber()
    {
        if (_grabber is null)
        {
            _grabber = new LinkGrabberWindow(_settings, AddFromGrabber) { Owner = this };
            _grabber.IsInDownloadList = address => Items.Any(item => string.Equals(item.Source.AbsoluteUri, address.AbsoluteUri, StringComparison.Ordinal));
            _grabber.LinkCountChanged += count =>
            {
                GrabberCount.Text = count.ToString();
                GrabberBadge.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
            };
            _grabber.MakeLinkFileRequested += jobs => OpenStudio().LoadJobs(jobs, "the LinkGrabber");
            _grabber.PasswordsFound += passwords =>
            {
                var current = _settings.Current.Extraction;
                var merged = current with { Passwords = current.Passwords.Concat(passwords).Distinct(StringComparer.Ordinal).ToArray() };
                _settings.Save(_settings.Current with { Extraction = merged });
                _downloads.Extraction = merged;
                LoadAppearanceControls();
            };
        }
        return _grabber;
    }

    private void GroupToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (!_groupingReady) return;
        ApplyGrouping();
        _settings.Save(_settings.Current with { GroupByPackage = GroupToggle.IsChecked == true });
    }

    /// <summary>Groups the queue by package, the way JDownloader's download list shows packages with their files.</summary>
    private void ApplyGrouping()
    {
        using (_itemsView.DeferRefresh())
        {
            _itemsView.GroupDescriptions.Clear();
            if (GroupToggle.IsChecked == true)
                _itemsView.GroupDescriptions.Add(new PropertyGroupDescription(nameof(DownloadItem.PackageLabel)));
        }
    }

    private void SpeedTimer_Tick(object? sender, EventArgs e)
    {
        Theme.Ticker.Tick++;
        var speed = Items.Where(item => item.State == DownloadState.Downloading).Sum(item => item.BytesPerSecond);
        SpeedChart.LimitBytesPerSecond = _settings.Current.Limits.GlobalSpeedLimitBytesPerSecond;
        SpeedChart.Push(speed);
        SpeedNowText.Text = $"{DownloadManager.Core.LinkGrabber.GrabbedLink.FormatBytes((long)speed)}/s";
        SpeedPeakText.Text = $"Peak {DownloadManager.Core.LinkGrabber.GrabbedLink.FormatBytes((long)SpeedChart.Peak)}/s in the last minute";
    }

    /// <summary>Hands the saved accounts and reconnect settings to the download engine.</summary>
    private void ApplyConnections()
    {
        DownloadManager.Core.Accounts.HostAccounts.Current = _settings.Current.Accounts.Select(Accounts.AccountSecrets.Load).ToArray();
        _reconnector.Settings = _settings.Current.Reconnect;
        DownloadManager.Core.Network.AppProxy.Settings = Accounts.AccountSecrets.UnprotectProxies(_settings.Current.Proxy);
    }

    private void OpenAccounts_Click(object sender, RoutedEventArgs e) => OpenAccounts();

    private void OpenAccounts()
    {
        CloseOverlays();
        new Accounts.AccountsWindow(_settings, _reconnector, ApplyConnections) { Owner = this }.ShowDialog();
    }

    private async void ReconnectNow()
    {
        if (!_settings.Current.Reconnect.Enabled)
        {
            Notify("Reconnect is off. Turn it on in Accounts and reconnect.");
            OpenAccounts();
            return;
        }
        await _reconnector.ReconnectAsync("asked from the command palette", CancellationToken.None);
    }

    private void ItemSpeed_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedItem is not { } item || (sender as FrameworkElement)?.Tag is not string tag) return;
        long? limit;
        if (tag == "custom")
        {
            var current = item.SpeedLimitBytesPerSecond is { } bytes ? (bytes / 1024d).ToString("0.##", System.Globalization.CultureInfo.CurrentCulture) : "512";
            var dialog = new TextPromptDialog("Speed limit for this download", "Kilobytes per second. 0 removes the limit. Brother Mode, schedules and the global limit still apply.",
                current, "Set limit", value => double.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.CurrentCulture, out var kb) && kb >= 0 && kb <= 10_000_000
                    ? null : "Enter a number of KB/s, such as 512.") { Owner = this };
            if (dialog.ShowDialog() != true) return;
            limit = (long)Math.Round(double.Parse(dialog.Value, System.Globalization.CultureInfo.CurrentCulture) * 1024);
        }
        else limit = long.Parse(tag, System.Globalization.CultureInfo.InvariantCulture);
        _downloads.SetSpeedLimit(item, limit is > 0 ? limit : null);
        Notify(limit is > 0 ? $"{item.FileName}: {item.SpeedLimitText.ToLowerInvariant()}." : $"{item.FileName}: no speed limit of its own.");
    }

    private void RenameItem_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedItem is not { } item) return;
        if (item.State == DownloadState.Downloading || item.ReceivedBytes > 0)
        {
            Notify("Only downloads that have not started can be renamed.");
            return;
        }
        var dialog = new TextPromptDialog("Rename download", $"Saved in {Path.GetDirectoryName(item.Destination)}.", item.FileName, "Rename",
            value => value.Length == 0 || value.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ? "Use a file name without \\ / : * ? \" < > |." : null) { Owner = this };
        if (dialog.ShowDialog() != true) return;
        if (_downloads.Rename(item, dialog.Value) is { } problem) Notify(problem, Notifications.NoticeKind.Warning);
    }

    private void InstallExtension_Click(object sender, RoutedEventArgs e) => InstallExtension();

    /// <summary>The quick install: registers native messaging, copies the extension and opens the browser's extensions page.</summary>
    private void InstallExtension()
    {
        CloseOverlays();
        var result = Browser.ExtensionInstaller.Install();
        if (result.Problem is null) Celebrate.CelebrationWindow.Success("Browser extension ready", "Native messaging is registered. One step is left in your browser: load the unpacked extension.");
        else Celebrate.CelebrationWindow.Failure("Extension setup did not finish", result.Problem);
        new Browser.ExtensionInstallWindow(result) { Owner = this }.ShowDialog();
    }

    /// <summary>Celebrates the first start after an install or an update, once per version.</summary>
    private void CelebrateInstallation()
    {
        var version = typeof(MainWindow).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";
        var previous = _settings.Current.LastRunVersion;
        var firstRun = Environment.GetCommandLineArgs().Any(argument => argument.Equals("--squirrel-firstrun", StringComparison.OrdinalIgnoreCase));
        if (previous == version && !firstRun) return;
        _settings.Save(_settings.Current with { LastRunVersion = version });
        if (_startHidden) return;
        if (firstRun || previous is null)
            Celebrate.CelebrationWindow.Success("Download Manager is installed", $"Version {version} is ready. Paste a link, or open the LinkGrabber to collect many at once.");
        else
            Celebrate.CelebrationWindow.Success($"Updated to {version}", $"You were on {previous}. Your downloads, settings and queue are kept.");
    }

    private void OpenStudio_Click(object sender, RoutedEventArgs e) => OpenStudio();

    private Studio.LinkFileStudioWindow OpenStudio()
    {
        CloseOverlays();
        if (_studio is null)
        {
            _studio = new Studio.LinkFileStudioWindow(_settings, jobs =>
            {
                var grabber = OpenLinkGrabber();
                foreach (var job in jobs) grabber.AddCrawlJob(job, "Link file studio");
            }) { Owner = this };
            _studio.Closed += (_, _) => _studio = null;
        }
        _studio.Show();
        _studio.Activate();
        return _studio;
    }

    private void OpenMachines_Click(object sender, RoutedEventArgs e) => OpenMachines();

    private void OpenMachines()
    {
        CloseOverlays();
        new MachinesWindow(_settings) { Owner = this }.ShowDialog();
    }

    private Studio.LinkFileStudioWindow? _studio;

    private void AddFromGrabber(IReadOnlyList<DownloadRequest> requests)
    {
        FileExistsPolicy? batch = null;
        var skipped = 0;
        foreach (var original in requests)
        {
            if (ResolveExisting(original, ref batch) is { } request) _downloads.Enqueue(request);
            else skipped++;
        }
        if (skipped > 0) Notify(skipped == 1 ? "1 file already existed and was skipped." : $"{skipped} files already existed and were skipped.");
        Motion.Ripple(MarkPulse, 1.9, 900);
        Notify(requests.Count == 1 ? "1 download added from the LinkGrabber." : $"{requests.Count} downloads added from the LinkGrabber.");
    }

    // File-exists policy

    /// <summary>
    /// Applies the file-exists setting to a new download: overwrite, keep both under a numbered name,
    /// skip (returns null), or ask. A choice made "for every file" holds for the rest of the batch.
    /// </summary>
    private DownloadRequest? ResolveExisting(DownloadRequest request, ref FileExistsPolicy? batchChoice)
    {
        var busy = Items.Any(item => string.Equals(item.Destination, request.Destination, StringComparison.OrdinalIgnoreCase) &&
                                     item.State is not (DownloadState.Completed or DownloadState.Canceled or DownloadState.Failed));
        if (!File.Exists(request.Destination) && !busy) return request;
        var renamed = UniquePath(request.Destination);
        var policy = batchChoice ?? _settings.Current.FileExists;
        if (policy == FileExistsPolicy.Ask)
        {
            var dialog = new FileExistsDialog(request.Destination, request.ExpectedBytes, renamed) { Owner = IsVisible ? this : null };
            policy = dialog.ShowDialog() == true ? dialog.Choice : FileExistsPolicy.Skip;
            if (dialog.ApplyToAll) batchChoice = policy;
        }
        // Two downloads into one file would corrupt it, so a busy destination is never overwritten.
        if (busy && policy == FileExistsPolicy.Overwrite) policy = FileExistsPolicy.KeepBoth;
        return policy switch
        {
            FileExistsPolicy.Overwrite => request,
            FileExistsPolicy.KeepBoth => request with { Destination = renamed, FileName = Path.GetFileName(renamed) },
            _ => null
        };
    }

    private string UniquePath(string path)
    {
        var folder = Path.GetDirectoryName(path) ?? string.Empty;
        var stem = Path.GetFileNameWithoutExtension(path);
        var extension = Path.GetExtension(path);
        for (var number = 2; ; number++)
        {
            var candidate = Path.Combine(folder, $"{stem} ({number}){extension}");
            if (!File.Exists(candidate) && !Items.Any(item => string.Equals(item.Destination, candidate, StringComparison.OrdinalIgnoreCase)))
                return candidate;
        }
    }

    // Scheduler

    private void FileExists_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_applyingSettings || FileExistsBox.SelectedIndex < 0) return;
        _settings.Save(_settings.Current with { FileExists = (FileExistsPolicy)FileExistsBox.SelectedIndex });
    }

    private void AddSchedule_Click(object sender, RoutedEventArgs e) => _scheduleRows.Add(new SchedulerRow());

    private void RemoveSchedule_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: SchedulerRow row }) _scheduleRows.Remove(row);
    }

    private void SaveSchedule_Click(object sender, RoutedEventArgs e)
    {
        var entries = new List<ScheduleEntry>();
        foreach (var row in _scheduleRows)
        {
            if (row.TryBuild(out var problem) is not { } entry)
            {
                ScheduleStatus.Text = problem;
                return;
            }
            entries.Add(entry);
        }
        _settings.Save(_settings.Current with { Schedule = entries });
        _scheduleCheckedAt = DateTime.Now;
        UpdateScheduleNext();
        ScheduleStatus.Text = entries.Count == 1 ? "1 entry saved." : $"{entries.Count} entries saved.";
    }

    private void UpdateScheduleNext()
    {
        var now = DateTime.Now;
        foreach (var row in _scheduleRows)
        {
            var entry = _settings.Current.Schedule.FirstOrDefault(item => item.Id == row.Id);
            row.Next = entry?.NextRun(now) is { } next ? $"Next: {next:ddd d MMM, HH:mm} · {entry.Describe()}" : entry is null ? "Not saved yet" : "Will not run again";
        }
    }

    /// <summary>Runs every scheduler entry whose time passed since the last check.</summary>
    private void RunDueSchedule()
    {
        var now = DateTime.Now;
        var since = _scheduleCheckedAt;
        _scheduleCheckedAt = now;
        var entries = _settings.Current.Schedule;
        var changed = false;
        var updated = entries.ToList();
        foreach (var entry in entries)
        {
            if (entry.NextRun(since) is not { } due || due > now) continue;
            RunScheduleAction(entry);
            if (entry.Repeat == ScheduleRepeat.Once)
            {
                updated[updated.IndexOf(entry)] = entry with { Enabled = false };
                changed = true;
            }
        }
        if (changed)
        {
            _settings.Save(_settings.Current with { Schedule = updated });
            LoadAppearanceControls();
        }
    }

    private void RunScheduleAction(ScheduleEntry entry)
    {
        var limits = _settings.Current.Limits;
        switch (entry.Action)
        {
            case ScheduleAction.StartAll: _downloads.StartAll(); break;
            case ScheduleAction.PauseAll: _downloads.StopAll(); break;
            case ScheduleAction.StopAfterCurrent: _downloads.HoldWaiting(); break;
            case ScheduleAction.SetGlobalSpeedLimit: limits = limits with { GlobalSpeedLimitBytesPerSecond = (long)Math.Round(entry.Value * 1048576) }; break;
            case ScheduleAction.RemoveGlobalSpeedLimit: limits = limits with { GlobalSpeedLimitBytesPerSecond = 0 }; break;
            case ScheduleAction.SetParallelDownloads: limits = limits with { MaxParallelDownloads = Math.Clamp((int)entry.Value, 1, 20) }; break;
        }
        if (limits != _settings.Current.Limits)
        {
            _settings.Save(_settings.Current with { Limits = limits });
            _downloads.Limits = limits;
            LoadAppearanceControls();
        }
        Notify($"Scheduler: {entry.Describe()}.");
    }

    // Queue control

    private void StartAll_Click(object sender, RoutedEventArgs e) { _downloads.StartAll(); Notify("Starting every paused and failed download."); }
    private void PauseAll_Click(object sender, RoutedEventArgs e) => PauseAll();

    private void StopAfterCurrent_Click(object sender, RoutedEventArgs e)
    {
        var held = _downloads.HoldWaiting();
        Notify(held == 0 ? "No waiting downloads to hold." : $"Running downloads will finish; {held} waiting download{(held == 1 ? " is" : "s are")} on hold.");
    }

    private void QueueGrid_RightButtonDown(object sender, MouseButtonEventArgs e)
    {
        var element = e.OriginalSource as DependencyObject;
        while (element is not null and not DataGridRow) element = System.Windows.Media.VisualTreeHelper.GetParent(element);
        if (element is DataGridRow row) row.IsSelected = true;
    }

    private void QueueGrid_KeyDown(object sender, KeyEventArgs e)
    {
        if (SelectedItem is not { } item) return;
        var alt = Keyboard.Modifiers == ModifierKeys.Alt;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        switch (key)
        {
            case Key.Home when alt: _downloads.Move(item, -2); break;
            case Key.Up when alt: _downloads.Move(item, -1); break;
            case Key.Down when alt: _downloads.Move(item, 1); break;
            case Key.End when alt: _downloads.Move(item, 2); break;
            case Key.Delete when Keyboard.Modifiers == ModifierKeys.Shift: DeleteFromDisk(QueueGrid); break;
            case Key.Delete: _downloads.Remove(item); break;
            case Key.F2: RenameItem_Click(sender, e); break;
            case Key.C when Keyboard.Modifiers == ModifierKeys.Control: CopyAddress_Click(sender, e); break;
            default: return;
        }
        e.Handled = true;
    }

    private void MoveTop_Click(object sender, RoutedEventArgs e) { if (SelectedItem is { } item) _downloads.Move(item, -2); }
    private void MoveUp_Click(object sender, RoutedEventArgs e) { if (SelectedItem is { } item) _downloads.Move(item, -1); }
    private void MoveDown_Click(object sender, RoutedEventArgs e) { if (SelectedItem is { } item) _downloads.Move(item, 1); }
    private void MoveBottom_Click(object sender, RoutedEventArgs e) { if (SelectedItem is { } item) _downloads.Move(item, 2); }

    private void Priority_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedItem is { } item && sender is FrameworkElement { Tag: string tag } && Enum.TryParse<DownloadPriority>(tag, out var priority))
            _downloads.SetPriority(item, priority);
    }

    private void Retry_Click(object sender, RoutedEventArgs e) { if (SelectedItem is { } item) _downloads.Retry(item); }

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedItem is not { } item) return;
        var target = File.Exists(item.Destination) ? $"/select,\"{item.Destination}\"" : $"\"{Path.GetDirectoryName(item.Destination)}\"";
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", target) { UseShellExecute = true }); }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException) { Notify($"The folder could not be opened: {exception.Message}", Notifications.NoticeKind.Error); }
    }

    private void CopyAddress_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedItem is not { } item) return;
        try { Clipboard.SetText(item.Source.AbsoluteUri); Notify("Address copied.", Notifications.NoticeKind.Success); }
        catch (System.Runtime.InteropServices.COMException) { Notify("The clipboard is busy. Try again."); }
    }

    private void RemoveItem_Click(object sender, RoutedEventArgs e) { if (SelectedItem is { } item) _downloads.Remove(item); }

    private void DeleteFromDisk_Click(object sender, RoutedEventArgs e) => DeleteFromDisk(sender as FrameworkElement);

    /// <summary>Removes the selected download and moves its file and leftover parts to the Recycle Bin, behind the super confirmation.</summary>
    private async void DeleteFromDisk(FrameworkElement? origin)
    {
        if (SelectedItem is not { } item) return;
        var files = DownloadFiles(item);
        var affected = files.Count == 0
            ? $"{item.FileName} leaves the list. No file for it exists on disk yet."
            : $"{item.FileName} leaves the list and {files.Count} file{(files.Count == 1 ? "" : "s")} in {Path.GetDirectoryName(item.Destination)} go to the Recycle Bin:\n" +
              string.Join("\n", files.Take(6).Select(Path.GetFileName)) + (files.Count > 6 ? $"\n…and {files.Count - 6} more" : string.Empty);
        if (!Safety.SuperConfirmWindow.Ask(origin ?? QueueGrid, $"Delete {item.FileName} from disk", affected,
                "Restore it from the Recycle Bin if you change your mind. The download itself cannot be resumed afterwards."))
            return;
        _downloads.Remove(item);
        // Give a cancelled transfer a moment to close its files.
        await Task.Delay(600);
        var problems = new List<string>();
        foreach (var file in DownloadFiles(item))
        {
            try
            {
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(file, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or OperationCanceledException or System.Security.SecurityException)
            {
                problems.Add($"{Path.GetFileName(file)}: {exception.Message}");
            }
        }
        if (problems.Count == 0) Notify($"{item.FileName} was removed and its files went to the Recycle Bin.", Notifications.NoticeKind.Success);
        else Notify("Some files could not be moved to the Recycle Bin: " + string.Join("; ", problems), Notifications.NoticeKind.Error);
    }

    /// <summary>The finished file and every partial file the app writes beside it for this download.</summary>
    private static List<string> DownloadFiles(DownloadItem item)
    {
        var files = new List<string>();
        var folder = Path.GetDirectoryName(item.Destination);
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return files;
        if (File.Exists(item.Destination)) files.Add(item.Destination);
        var name = Path.GetFileName(item.Destination);
        try
        {
            files.AddRange(Directory.EnumerateFiles(folder, name + ".*")
                .Where(path => Path.GetFileName(path).Contains("download-manager", StringComparison.Ordinal)));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
        return files;
    }

    // When all downloads finish

    private FinishAction _finishAction = FinishAction.DoNothing;
    private bool _completedThisSession;
    private System.Windows.Threading.DispatcherTimer? _finishTimer;
    private int _finishCountdown;

    private void FinishAction_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (FinishActionBox.SelectedIndex < 0) return;
        _finishAction = (FinishAction)FinishActionBox.SelectedIndex;
        CheckFinished();
    }

    private bool _allFinishedFired;

    /// <summary>Runs the event actions for a finished or failed download, and for its package when that is complete.</summary>
    private void OnDownloadEnded(DownloadItem item, DownloadState state)
    {
        FireEvent(state == DownloadState.Completed ? DownloadManager.Core.Events.EventTrigger.DownloadFinished : DownloadManager.Core.Events.EventTrigger.DownloadFailed, item, item.Error);
        if (state == DownloadState.Completed && item.PackageName is { } package &&
            Items.Where(other => other.PackageName == package).All(other => other.State == DownloadState.Completed))
            FireEvent(DownloadManager.Core.Events.EventTrigger.PackageFinished, item, null);
        if (state == DownloadState.Completed && _settings.Current.FinishedCleanup == FinishedCleanup.Immediately)
            _downloads.Remove(item);
    }

    private void FireEvent(DownloadManager.Core.Events.EventTrigger trigger, DownloadItem? item, string? error, string? folder = null)
    {
        var rules = _settings.Current.EventActions;
        if (rules.Count == 0) return;
        var context = item is null
            ? new DownloadManager.Core.Events.EventContext(trigger, string.Empty, string.Empty, folder ?? _settings.Current.DownloadRoot, string.Empty, string.Empty, string.Empty, null, error)
            : new DownloadManager.Core.Events.EventContext(trigger, item.FileName, item.Destination, folder ?? Path.GetDirectoryName(item.Destination) ?? string.Empty,
                item.PackageLabel, item.Source.AbsoluteUri, item.SourceHost, item.TotalBytes, error);
        foreach (var problem in DownloadManager.Core.Events.EventActionRunner.Run(rules, context, Notify)) Notify(problem, Notifications.NoticeKind.Warning);
    }

    private void EventActions_Click(object sender, RoutedEventArgs e) => OpenEventActions();

    private void Changelog_Click(object sender, RoutedEventArgs e) => OpenChangelog();

    private void SettingsHistory_Click(object sender, RoutedEventArgs e) => OpenSettingsHistory();

    private void OpenSettingsHistory()
    {
        CloseOverlays();
        new SettingsHistoryWindow(_settings, ApplyStoredSettings) { Owner = this }.Show();
    }

    /// <summary>Applies settings that were changed outside the settings panel (restore, import, setup) to the running app.</summary>
    private void ApplyStoredSettings()
    {
        _downloads.Limits = _settings.Current.Limits;
        LoadAppearanceControls();
        if (StartupRegistration.Apply(_settings.Current.StartWithWindows) is { } problem) Notify(problem, Notifications.NoticeKind.Warning);
    }

    private void ExportSettings_Click(object sender, RoutedEventArgs e) => ExportSettings();

    private void ExportSettings()
    {
        var dialog = new Microsoft.Win32.SaveFileDialog { Title = "Export settings", FileName = "download-manager-settings", Filter = "Settings (*.json)|*.json" };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            File.WriteAllText(dialog.FileName, _settings.Export());
            Notify($"Settings exported to {Path.GetFileName(dialog.FileName)}. Accounts and proxies were left out.", Notifications.NoticeKind.Success);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Notify("The settings could not be exported: " + exception.Message, Notifications.NoticeKind.Error);
        }
    }

    private void ImportSettings_Click(object sender, RoutedEventArgs e) => ImportSettings(sender as FrameworkElement);

    private void ImportSettings(FrameworkElement? origin)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Title = "Import settings", Filter = "Settings (*.json)|*.json" };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            var info = new FileInfo(dialog.FileName);
            if (info.Length > 5_000_000) throw new IOException("The file is larger than 5 MB, so it is not a settings export.");
            var (settings, changed) = _settings.PrepareImport(File.ReadAllText(dialog.FileName));
            if (changed.Count == 0)
            {
                Notify("That file has the same settings you already have. Nothing changed.");
                return;
            }
            var names = string.Join(", ", changed.Take(12).Select(SettingsHistory.Describe)) + (changed.Count > 12 ? $" and {changed.Count - 12} more" : string.Empty);
            if (!Safety.SuperConfirmWindow.Ask(origin, $"Replace {changed.Count} setting{(changed.Count == 1 ? "" : "s")}",
                    $"From {info.Name}: {names}. Accounts and proxies stay as they are.",
                    "Each replaced value stays in the settings history, so it can be restored one by one."))
                return;
            _settings.Save(settings);
            ApplyStoredSettings();
            Notify($"Imported {changed.Count} setting{(changed.Count == 1 ? "" : "s")} from {info.Name}.", Notifications.NoticeKind.Success);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or NotSupportedException or InvalidOperationException)
        {
            Notify("The settings could not be imported: " + exception.Message, Notifications.NoticeKind.Error);
        }
    }

    private void SetupWizard_Click(object sender, RoutedEventArgs e) => OpenSetupWizard();

    /// <summary>Runs the setup wizard, applies what it saved to the running app, then offers the tour.</summary>
    private void OpenSetupWizard(int startStep = 0)
    {
        CloseOverlays();
        var wizard = new Onboarding.SetupWizardWindow(_settings, startStep) { Owner = this };
        var finished = wizard.ShowDialog() == true;
        ApplyStoredSettings();
        if (!finished)
        {
            Notify("Setup is paused. It continues from the same step next time, or run it from Settings.");
            return;
        }
        Celebrate.CelebrationWindow.Success("Setup is done", "Paste a link, or open the LinkGrabber to collect many at once.");
        if (wizard.StartTour) StartTour();
    }

    private void Tour_Click(object sender, RoutedEventArgs e) => StartTour();

    /// <summary>A guided walk through the main window's real controls.</summary>
    private void StartTour()
    {
        CloseOverlays();
        if (!_settings.Current.TourOffered) _settings.Save(_settings.Current with { TourOffered = true });
        var overlay = Onboarding.TourOverlay.Start(RootGrid,
        [
            new(UrlBox, "Add a download", "Paste a direct link here and press Enter. The app picks the folder from the file type."),
            new(LinkGrabberButton, "Collect many links", "The LinkGrabber checks pasted text, pages and the clipboard, groups links into packages and lets you choose which to start."),
            new(QueueGrid, "Your queue", "Every download, grouped by package. Right-click a row for speed limits, renaming, priority and more; the menu has its own search."),
            new(QueueSearchBox, "Find a download", "Search the queue by name or address. The .* switch turns on regular expressions."),
            new(BrotherModeButton, "Brother Mode", "Slows downloads while someone else needs the internet, on a schedule or with one click."),
            new(ExtensionButton, "Browser extension", "Sends downloads from Chrome, Edge or Brave straight here."),
            new(PaletteChip, "Search everything", "Ctrl+Shift+F finds any action, setting or download. The tour, setup and changelog are there too."),
            new(NotificationsButton, "Notifications", "Every message is kept here, with search. Warnings stay on screen until you dismiss them."),
            new(SettingsButton, "Settings", "Folders, speed, startup, accounts, event actions and more. Run setup or this tour again from Settings › About and help.")
        ], () => Notify("Tour finished. Run it again from Settings, or search for \u201Ctour\u201D with Ctrl+Shift+F."));
        if (overlay is null) Notify("The tour needs the main window to be open.");
    }

    private void OpenChangelog()
    {
        CloseOverlays();
        new Help.ChangelogWindow { Owner = this }.Show();
    }

    private void OpenEventActions()
    {
        CloseOverlays();
        new Events.EventActionsWindow(_settings) { Owner = this }.ShowDialog();
    }

    private void CheckFinished()
    {
        if (!_allFinishedFired && _completedThisSession &&
            !Items.Any(item => item.State is DownloadState.Downloading or DownloadState.Queued or DownloadState.Deferred))
        {
            _allFinishedFired = true;
            FireEvent(DownloadManager.Core.Events.EventTrigger.AllFinished, null, null);
        }
        if (_finishAction == FinishAction.DoNothing || !_completedThisSession || _finishTimer is not null) return;
        if (Items.Any(item => item.State is DownloadState.Downloading or DownloadState.Queued or DownloadState.Deferred)) return;
        _finishCountdown = 60;
        _finishTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _finishTimer.Tick += (_, _) =>
        {
            _finishCountdown--;
            UpdateFinishBanner();
            if (_finishCountdown > 0) return;
            StopFinishCountdown();
            RunFinishAction();
        };
        FinishBanner.Visibility = Visibility.Visible;
        UpdateFinishBanner();
        _finishTimer.Start();
        if (!IsVisible) _tray?.Notify("All downloads finished", $"{FinishLabel(_finishAction)} in 60 seconds. Open the app to cancel.");
    }

    private void UpdateFinishBanner() =>
        FinishBannerText.Text = $"All downloads finished · {FinishLabel(_finishAction)} in 0:{_finishCountdown:00}";

    private static string FinishLabel(FinishAction action) => action switch
    {
        FinishAction.CloseApp => "Closing the app",
        FinishAction.Sleep => "Sleeping",
        FinishAction.Hibernate => "Hibernating",
        FinishAction.ShutDown => "Shutting down",
        _ => "Nothing"
    };

    private void StopFinishCountdown()
    {
        _finishTimer?.Stop();
        _finishTimer = null;
        FinishBanner.Visibility = Visibility.Collapsed;
    }

    private void CancelFinishAction_Click(object sender, RoutedEventArgs e)
    {
        StopFinishCountdown();
        FinishActionBox.SelectedIndex = 0;
        Notify("The finish action was canceled.");
    }

    private void RunFinishAction()
    {
        var action = _finishAction;
        FinishActionBox.SelectedIndex = 0;
        switch (action)
        {
            case FinishAction.CloseApp:
                ExitApplication();
                break;
            case FinishAction.Sleep:
                System.Windows.Forms.Application.SetSuspendState(System.Windows.Forms.PowerState.Suspend, false, false);
                break;
            case FinishAction.Hibernate:
                System.Windows.Forms.Application.SetSuspendState(System.Windows.Forms.PowerState.Hibernate, false, false);
                break;
            case FinishAction.ShutDown:
                try
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("shutdown.exe", "/s /t 0") { CreateNoWindow = true, UseShellExecute = false });
                    ExitApplication();
                }
                catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException)
                {
                    Notify($"Windows could not be shut down: {exception.Message}", Notifications.NoticeKind.Error);
                }
                break;
        }
    }

    private sealed record PaletteEntry(string Glyph, string Title, string Hint, string Shortcut, Action Run);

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
