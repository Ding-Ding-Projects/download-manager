using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using DownloadManager.App.Machines;
using DownloadManager.App.Settings;
using DownloadManager.App.Theme;
using DownloadManager.Core.Downloads;
using DownloadManager.Core.LinkGrabber;
using Microsoft.Win32;

namespace DownloadManager.App.Grabber;

/// <summary>
/// Collects links from pasted text, dropped text and the clipboard, checks them, groups them into
/// packages with their own folders, and hands the selected ones to the download queue.
/// </summary>
public partial class LinkGrabberWindow : Window
{
    private readonly SettingsStore _settings;
    private readonly Action<IReadOnlyList<DownloadRequest>> _addToQueue;
    private readonly ObservableCollection<GrabbedPackage> _packages = [];
    private readonly DispatcherTimer _clipboardTimer = new() { Interval = TimeSpan.FromSeconds(1.2) };
    private readonly SemaphoreSlim _checkGate = new(4, 4);
    private readonly CancellationTokenSource _closing = new();
    private string? _lastClipboardText;
    private SearchMatcher _search = SearchMatcher.Everything;
    private int _checking;
    // Packages the user already started. Parts found later join the queue straight away.
    private readonly Dictionary<string, (string Folder, string Name, string? MachineId)> _prestarted = new(StringComparer.Ordinal);

    public LinkGrabberWindow(SettingsStore settings, Action<IReadOnlyList<DownloadRequest>> addToQueue)
    {
        InitializeComponent();
        WindowFrame.Attach(this);
        _settings = settings;
        _addToQueue = addToQueue;
        PackageList.ItemsSource = _packages;
        RefreshMachines();
        Activated += (_, _) => RefreshMachines();
        _clipboardTimer.Tick += ClipboardTimer_Tick;
        UpdateSummary();
    }

    /// <summary>Raised whenever the number of collected links changes, for the main window's badge.</summary>
    public event Action<int>? LinkCountChanged;

    public int LinkCount => _packages.Sum(package => package.Links.Count);

    /// <summary>Adds every link found in the text. Returns how many new links were added.</summary>
    public int AddFromText(string? text)
    {
        var known = new HashSet<string>(_packages.SelectMany(package => package.Links).Select(link => link.Source.AbsoluteUri));
        var added = new List<GrabbedLink>();
        var late = new List<DownloadRequest>();
        foreach (var uri in LinkCrawler.ExtractLinks(text))
        {
            if (!known.Add(uri.AbsoluteUri)) continue;
            var link = new GrabbedLink(uri, LinkCrawler.SuggestFileName(uri));
            link.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName is nameof(GrabbedLink.Selected) or nameof(GrabbedLink.Size) or nameof(GrabbedLink.Status))
                    Dispatcher.BeginInvoke(UpdateSummary);
            };
            var key = LinkCrawler.PackageNameFor(link);
            if (_prestarted.TryGetValue(key, out var started))
            {
                late.Add(ToRequest(link, started.Folder, started.MachineId));
                continue;
            }
            PackageFor(link).Links.Add(link);
            added.Add(link);
        }
        if (late.Count > 0)
        {
            _addToQueue(late);
            FoundText.Text = late.Count == 1
                ? "1 late part joined its started package in the queue."
                : $"{late.Count} late parts joined their started packages in the queue.";
        }
        if (added.Count > 0)
        {
            ApplySearch();
            UpdateSummary();
            LinkCountChanged?.Invoke(LinkCount);
            foreach (var link in added) _ = CheckAsync(link);
        }
        return added.Count + late.Count;
    }

    private static DownloadRequest ToRequest(GrabbedLink link, string folder, string? machineId)
    {
        var name = Path.GetFileName(link.FileName);
        if (string.IsNullOrWhiteSpace(name)) name = "download";
        return new DownloadRequest(link.Source, name, Path.Combine(folder, name), link.Category, null, link.Size, null, machineId);
    }

    private void RefreshMachines()
    {
        var selected = (MachineBox.SelectedItem as MachineChoice)?.MachineId;
        var choices = MachineChoice.From(_settings);
        MachineBox.ItemsSource = choices;
        MachineBox.SelectedItem = choices.FirstOrDefault(choice => choice.MachineId == selected) ?? choices[0];
    }

    private GrabbedPackage PackageFor(GrabbedLink link)
    {
        var key = LinkCrawler.PackageNameFor(link);
        var package = _packages.FirstOrDefault(item => item.Key == key);
        if (package is not null) return package;
        package = new GrabbedPackage(key, key, _settings.Current.FolderFor(link.Category));
        _packages.Add(package);
        if (PackageList.ItemContainerGenerator.ContainerFromItem(package) is UIElement container) Motion.Entrance(container);
        return package;
    }

    private async Task CheckAsync(GrabbedLink link)
    {
        Interlocked.Increment(ref _checking);
        UpdateSummary();
        try
        {
            await _checkGate.WaitAsync(_closing.Token);
            try { await LinkCrawler.CheckAsync(link, _closing.Token); }
            finally { _checkGate.Release(); }
        }
        catch (OperationCanceledException)
        {
            return;
        }
        finally
        {
            Interlocked.Decrement(ref _checking);
        }
        if (!_closing.IsCancellationRequested) UpdateSummary();
    }

    private void UpdateSummary()
    {
        var links = _packages.SelectMany(package => package.Links).ToArray();
        var selected = links.Where(link => link.Selected && link.Status != LinkStatus.Offline).ToArray();
        var bytes = selected.Where(link => link.Size is not null).Sum(link => link.Size!.Value);
        var offline = links.Count(link => link.Status == LinkStatus.Offline);
        EmptyState.Visibility = links.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        SelectionText.Text = links.Length == 0
            ? "Nothing collected yet"
            : $"{selected.Length} of {links.Length} selected · {GrabbedLink.FormatBytes(bytes)}" +
              (offline > 0 ? $" · {offline} offline" : string.Empty);
        AddSelectedButton.IsEnabled = selected.Length > 0;
        foreach (var package in _packages)
            package.Prestarted = _prestarted.ContainsKey(package.Key);
        var checking = Volatile.Read(ref _checking);
        CheckProgressText.Text = checking > 0 ? $"Checking {checking} link{(checking == 1 ? "" : "s")}…" : string.Empty;
    }

    // Input

    private readonly ObservableCollection<FoundLinkRow> _found = [];

    private void PasteBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        var known = new HashSet<string>(_packages.SelectMany(package => package.Links).Select(link => link.Source.AbsoluteUri));
        _found.Clear();
        foreach (var uri in LinkCrawler.ExtractLinks(PasteBox.Text))
            _found.Add(new FoundLinkRow(uri, LinkCrawler.SuggestFileName(uri), known.Contains(uri.AbsoluteUri)));
        FoundList.ItemsSource ??= _found;
        FoundPanel.Visibility = _found.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        ApplyFoundSearch();
        var fresh = _found.Count(row => !row.IsDuplicate);
        FoundText.Text = _found.Count switch
        {
            0 => "Paste text that contains links, or press Ctrl+V anywhere in this window.",
            1 => fresh == 1 ? "1 link found · 1 new" : "1 link found · already in the list",
            _ => $"{_found.Count} links found · {fresh} new"
        };
    }

    private void FoundSearch_Changed(object sender, RoutedEventArgs e) => ApplyFoundSearch();

    private void ApplyFoundSearch()
    {
        if (FoundSearchBox is null || FoundRegexToggle is null) return;
        var search = SearchMatcher.Create(FoundSearchBox.Text, FoundRegexToggle.IsChecked == true);
        foreach (var row in _found) row.Visible = search.Matches(row.Source.AbsoluteUri, row.FileName);
    }

    private void FoundSelectAll_Click(object sender, RoutedEventArgs e)
    {
        foreach (var row in _found.Where(row => row.Visible)) row.Checked = true;
    }

    private void FoundSelectNone_Click(object sender, RoutedEventArgs e)
    {
        foreach (var row in _found.Where(row => row.Visible)) row.Checked = false;
    }

    private void FindLinks_Click(object sender, RoutedEventArgs e)
    {
        var chosen = _found.Where(row => row.Checked).Select(row => row.Source.AbsoluteUri);
        var added = AddFromText(string.Join("\n", chosen));
        if (added > 0)
        {
            PasteBox.Clear();
            FoundText.Text = $"Added {added} link{(added == 1 ? "" : "s")}.";
        }
        else
        {
            FoundText.Text = "No new links in that text.";
            Motion.Shake(AddCard);
        }
    }

    private void PasteClipboard_Click(object sender, RoutedEventArgs e)
    {
        if (ReadClipboard() is { } text) PasteBox.Text = text;
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.Control && !PasteBox.IsKeyboardFocusWithin &&
            Keyboard.FocusedElement is not TextBox)
        {
            var added = AddFromText(ReadClipboard());
            FoundText.Text = added > 0 ? $"Added {added} link{(added == 1 ? "" : "s")} from the clipboard." : "The clipboard has no new links.";
            e.Handled = true;
        }
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        var text = e.Data.GetDataPresent(DataFormats.UnicodeText) ? e.Data.GetData(DataFormats.UnicodeText) as string
            : e.Data.GetDataPresent(DataFormats.Text) ? e.Data.GetData(DataFormats.Text) as string
            : null;
        var added = AddFromText(text);
        FoundText.Text = added > 0 ? $"Added {added} dropped link{(added == 1 ? "" : "s")}." : "The dropped item has no new links.";
    }

    private void WatchClipboard_Changed(object sender, RoutedEventArgs e)
    {
        if (WatchClipboardSwitch.IsChecked == true)
        {
            _lastClipboardText = ReadClipboard();
            _clipboardTimer.Start();
            FoundText.Text = "Watching the clipboard. Copy text with links and they appear here.";
        }
        else
        {
            _clipboardTimer.Stop();
        }
    }

    private void ClipboardTimer_Tick(object? sender, EventArgs e)
    {
        var text = ReadClipboard();
        if (text is null || text == _lastClipboardText) return;
        _lastClipboardText = text;
        var added = AddFromText(text);
        if (added > 0) FoundText.Text = $"Added {added} link{(added == 1 ? "" : "s")} from the clipboard.";
    }

    private static string? ReadClipboard()
    {
        try
        {
            return Clipboard.ContainsText() ? Clipboard.GetText() : null;
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            return null; // another program is holding the clipboard; try again on the next tick
        }
    }

    // Search

    private void Search_Changed(object sender, RoutedEventArgs e)
    {
        if (SearchBox is null || SearchRegexToggle is null) return;
        _search = SearchMatcher.Create(SearchBox.Text, SearchRegexToggle.IsChecked == true);
        ApplySearch();
        if (_search.Error is { } error) CheckProgressText.Text = error;
    }

    private void ApplySearch()
    {
        foreach (var package in _packages)
        {
            var any = false;
            foreach (var link in package.Links)
            {
                link.Visible = _search.Matches(link.FileName, link.Host, package.Name, link.StatusText, link.Category.ToString());
                any |= link.Visible;
            }
            package.Visible = any;
        }
    }

    // Packages and actions

    private void BrowsePackage_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: GrabbedPackage package }) return;
        var dialog = new OpenFolderDialog
        {
            Title = $"Choose the folder for {package.Name}",
            InitialDirectory = Directory.Exists(package.Folder) ? package.Folder : null
        };
        if (dialog.ShowDialog(this) == true) package.Folder = dialog.FolderName;
    }

    private void RemoveOffline_Click(object sender, RoutedEventArgs e)
    {
        foreach (var package in _packages.ToArray())
        {
            foreach (var link in package.Links.Where(link => link.Status == LinkStatus.Offline).ToArray())
                package.Links.Remove(link);
            if (package.Links.Count == 0) _packages.Remove(package);
        }
        UpdateSummary();
        LinkCountChanged?.Invoke(LinkCount);
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        _packages.Clear();
        _prestarted.Clear();
        UpdateSummary();
        LinkCountChanged?.Invoke(LinkCount);
    }

    private void AddSelected_Click(object sender, RoutedEventArgs e)
    {
        var requests = new List<DownloadRequest>();
        // Every link in one start uses the same machine, so a multi-part set is never split across computers.
        var machineId = (MachineBox.SelectedItem as MachineChoice)?.MachineId;
        foreach (var package in _packages.ToArray())
        {
            var folder = string.IsNullOrWhiteSpace(package.Folder) ? _settings.Current.DownloadRoot : package.Folder.Trim();
            var startedAny = false;
            var partSet = false;
            // Links still being checked are included: they start now instead of waiting for the check.
            foreach (var link in package.Links.Where(link => link.Selected && link.Status != LinkStatus.Offline).ToArray())
            {
                requests.Add(ToRequest(link, folder, machineId));
                package.Links.Remove(link);
                startedAny = true;
                partSet |= !string.Equals(link.Host, package.Key, StringComparison.OrdinalIgnoreCase);
            }
            // Only multi-part sets keep collecting late parts; a host group never starts unrelated links on its own.
            if (startedAny && partSet) _prestarted[package.Key] = (folder, package.Name, machineId);
            if (package.Links.Count == 0) _packages.Remove(package);
        }
        if (requests.Count == 0) return;
        _addToQueue(requests);
        UpdateSummary();
        LinkCountChanged?.Invoke(LinkCount);
        FoundText.Text = $"Started {requests.Count} download{(requests.Count == 1 ? "" : "s")}. Parts found later for these packages start automatically.";
    }

    /// <summary>When false, closing only hides the window so the collected links stay for later.</summary>
    public bool AllowClose { get; set; }

    private void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (AllowClose) return;
        e.Cancel = true;
        Hide();
    }

    private void Window_Closed(object? sender, EventArgs e)
    {
        _clipboardTimer.Stop();
        _closing.Cancel();
    }
}
