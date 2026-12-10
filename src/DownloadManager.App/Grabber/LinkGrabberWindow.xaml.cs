using System.Collections.ObjectModel;
using System.IO;
using System.Net.Http;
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
        Activated += (_, _) =>
        {
            RefreshMachines();
            UpdatePackagizerLabel();
        };
        UpdatePackagizerLabel();
        _clipboardTimer.Tick += ClipboardTimer_Tick;
        UpdateSummary();
    }

    /// <summary>Raised whenever the number of collected links changes, for the main window's badge.</summary>
    public event Action<int>? LinkCountChanged;

    public int LinkCount => _packages.Sum(package => package.Links.Count);

    /// <summary>Adds every link found in the text. Returns how many new links were added.</summary>
    public int AddFromText(string? text) => AddLinks(text, null, null, bypassFilters: false).Count;

    private readonly List<(Uri Uri, string? Package, string? Folder)> _filtered = [];

    /// <summary>
    /// Adds every new link in the text. A package name and folder from a crawljob override the automatic
    /// grouping. Filter rules skip links or add them unchecked unless <paramref name="bypassFilters"/> is set.
    /// Returns the links that joined the list or went straight to the queue as late parts.
    /// </summary>
    private List<GrabbedLink> AddLinks(string? text, string? packageName, string? folder, bool bypassFilters)
    {
        var known = new HashSet<string>(_packages.SelectMany(package => package.Links).Select(link => link.Source.AbsoluteUri));
        var added = new List<GrabbedLink>();
        var late = new List<DownloadRequest>();
        var autoStart = new List<GrabbedLink>();
        var filtered = 0;
        foreach (var uri in LinkCrawler.ExtractLinks(text))
        {
            if (!known.Add(uri.AbsoluteUri)) continue;
            var link = new GrabbedLink(uri, LinkCrawler.SuggestFileName(uri));
            // Like JDownloader, a link that is already in the download list is added unchecked so it is not fetched twice.
            if (IsInDownloadList?.Invoke(uri) == true)
            {
                link.Selected = false;
                link.StatusDetail = "Already in the download list.";
            }
            if (!bypassFilters && MatchingFilter(link) is { } rule)
            {
                if (rule.Action == FilterAction.DoNotAdd)
                {
                    _filtered.Add((uri, packageName, folder));
                    filtered++;
                    continue;
                }
                link.Selected = false;
                link.StatusDetail = $"Added unchecked by the filter \u201C{rule.Name}\u201D.";
            }
            link.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName is nameof(GrabbedLink.Selected) or nameof(GrabbedLink.Size) or nameof(GrabbedLink.Status))
                    Dispatcher.BeginInvoke(UpdateSummary);
            };
            var linkPackage = packageName;
            var linkFolder = folder;
            if (Packagizer.Apply(_settings.Current.PackagizerRules, uri, link.FileName) is { } packagizer)
            {
                link.Packagizer = packagizer;
                if (linkPackage is null && packagizer.PackageName is { } packageTemplate)
                    linkPackage = NullIfBlank(Packagizer.Expand(packageTemplate, uri, link.FileName, null, packagizer.Groups));
                if (string.IsNullOrWhiteSpace(linkFolder) && packagizer.Folder is { } folderTemplate)
                    linkFolder = ResolveFolder(Packagizer.Expand(folderTemplate, uri, link.FileName, linkPackage, packagizer.Groups));
                link.StatusDetail ??= "Packagizer: " + string.Join(", ", packagizer.Rules);
                if (packagizer.AutoStart && link.Selected) autoStart.Add(link);
            }
            var key = linkPackage ?? LinkCrawler.PackageNameFor(link);
            if (_prestarted.TryGetValue(key, out var started))
            {
                late.Add(ToRequest(link, started.Folder, started.MachineId, started.Name));
                added.Add(link);
                continue;
            }
            PackageFor(link, linkPackage, linkFolder).Links.Add(link);
            added.Add(link);
        }
        // Links a Packagizer rule marks to start go to the queue now instead of waiting for review.
        if (autoStart.Count > 0) StartLinks(autoStart);
        if (late.Count > 0)
        {
            _addToQueue(late);
            FoundText.Text = late.Count == 1
                ? "1 late part joined its started package in the queue."
                : $"{late.Count} late parts joined their started packages in the queue.";
        }
        if (added.Count > late.Count)
        {
            ApplySearch();
            UpdateSummary();
            LinkCountChanged?.Invoke(LinkCount);
            foreach (var link in added.Where(link => _packages.Any(package => package.Links.Contains(link)))) _ = CheckAsync(link);
        }
        if (filtered > 0) UpdateFilteredLine();
        return added;
    }

    private static string? NullIfBlank(string value) => string.IsNullOrWhiteSpace(value) ? null : value;

    /// <summary>A Packagizer folder may be relative; it then sits inside the download folder.</summary>
    private string? ResolveFolder(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) return null;
        try
        {
            var full = Path.IsPathRooted(folder) ? folder : Path.Combine(_settings.Current.DownloadRoot, folder);
            return Path.GetFullPath(full);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }

    private LinkFilterRule? MatchingFilter(GrabbedLink link) =>
        _settings.Current.LinkFilters.FirstOrDefault(rule => rule.Matches(link.FileName, link.Source, link.Size));

    private void UpdateFilteredLine()
    {
        FilteredText.Visibility = _filtered.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        FilteredText.Text = _filtered.Count == 1 ? "1 link hidden by filters." : $"{_filtered.Count} links hidden by filters.";
        ShowFilteredButton.Visibility = FilteredText.Visibility;
    }

    private void ShowFiltered_Click(object sender, RoutedEventArgs e)
    {
        var hidden = _filtered.ToArray();
        _filtered.Clear();
        foreach (var group in hidden.GroupBy(item => (item.Package, item.Folder)))
            AddLinks(string.Join("\n", group.Select(item => item.Uri.AbsoluteUri)), group.Key.Package, group.Key.Folder, bypassFilters: true);
        UpdateFilteredLine();
    }

    /// <summary>Adds the links of a crawljob, with its package, folder and passwords, and starts them when it asks to.</summary>
    public int AddCrawlJob(CrawlJob job, string source)
    {
        if (!job.Enabled) return 0;
        if (job.ExtractPasswords.Count > 0) PasswordsFound?.Invoke(job.ExtractPasswords);
        var previousDeep = DeepCrawlSwitch.IsChecked;
        if (job.DeepAnalyse is { } deep) DeepCrawlSwitch.IsChecked = deep;
        var added = AddLinks(job.Text, job.PackageName, job.DownloadFolder, bypassFilters: false);
        DeepCrawlSwitch.IsChecked = previousDeep;
        if (added.Count > 0 && (job.AutoStart || job.AutoConfirm)) StartLinks(added);
        FoundText.Text = $"{source} · {added.Count} link{(added.Count == 1 ? "" : "s")}" +
                         (job.PackageName is { } name ? $" into package {name}" : string.Empty) +
                         (job.AutoStart || job.AutoConfirm ? " · started" : string.Empty);
        return added.Count;
    }

    private void OpenPackagizer_Click(object sender, RoutedEventArgs e) => OpenPackagizer();

    /// <summary>Opens the Packagizer rules. New rules apply to links added from then on.</summary>
    public void OpenPackagizer()
    {
        if (new Packaging.PackagizerWindow(_settings) { Owner = this }.ShowDialog() == true) UpdatePackagizerLabel();
    }

    private void UpdatePackagizerLabel()
    {
        var count = _settings.Current.PackagizerRules.Count(rule => rule.Enabled);
        PackagizerButtonText.Text = count == 0 ? "Packagizer rules" : $"Packagizer rules ({count} on)";
    }

    /// <summary>Tells whether an address is already in the download list, so the LinkGrabber can flag duplicates.</summary>
    public Func<Uri, bool>? IsInDownloadList { get; set; }

    /// <summary>Raised when the user asks to turn the current packages into a link file.</summary>
    public event Action<IReadOnlyList<CrawlJob>>? MakeLinkFileRequested;

    private void MakeLinkFile_Click(object sender, RoutedEventArgs e)
    {
        var jobs = _packages.Where(package => package.Links.Count > 0).Select(package => new CrawlJob
        {
            Text = string.Join("\n", package.Links.Select(link => link.Source.AbsoluteUri)),
            PackageName = package.Name,
            DownloadFolder = package.Folder
        }).ToList();
        if (jobs.Count == 0)
        {
            FoundText.Text = "Add links first, then make a link file from them.";
            return;
        }
        MakeLinkFileRequested?.Invoke(jobs);
    }

    /// <summary>Adds every file in a Metalink as one link with its name, size, checksum and mirrors, in one package.</summary>
    public int AddMetalink(string content, string source)
    {
        IReadOnlyList<MetalinkFile> files;
        try
        {
            files = MetalinkReader.Read(content);
        }
        catch (System.Xml.XmlException exception)
        {
            FoundText.Text = $"{source} is not a valid Metalink: {exception.Message}";
            return 0;
        }
        var package = Path.GetFileNameWithoutExtension(source);
        var count = 0;
        foreach (var file in files)
        {
            foreach (var link in AddLinks(file.Mirrors[0].AbsoluteUri, package, null, bypassFilters: false))
            {
                link.FileName = file.Name;
                if (file.Size is { } size) link.Size = size;
                link.ExpectedHash = file.ExpectedHash;
                link.Mirrors = file.Mirrors.Skip(1).ToArray();
                count++;
            }
        }
        var hashed = files.Count(file => file.ExpectedHash is not null);
        FoundText.Text = files.Count == 0
            ? $"{source} lists no files with a usable address."
            : $"{source} · {count} file{(count == 1 ? "" : "s")} into package {package}" + (hashed > 0 ? $" · {hashed} with checksums" : string.Empty);
        return count;
    }

    /// <summary>Raised when a crawljob brings archive passwords, so they join the extraction password list.</summary>
    public event Action<IReadOnlyList<string>>? PasswordsFound;

    private void StartLinks(IReadOnlyCollection<GrabbedLink> links)
    {
        var machineId = (MachineBox.SelectedItem as MachineChoice)?.MachineId;
        var requests = new List<DownloadRequest>();
        foreach (var package in _packages.ToArray())
        {
            var folder = string.IsNullOrWhiteSpace(package.Folder) ? _settings.Current.DownloadRoot : package.Folder.Trim();
            var started = false;
            foreach (var link in package.Links.Where(link => links.Contains(link) && link.Selected).ToArray())
            {
                requests.Add(ToRequest(link, folder, machineId, package.Name));
                package.Links.Remove(link);
                started = true;
            }
            if (started) _prestarted[package.Key] = (folder, package.Name, machineId);
            if (package.Links.Count == 0) _packages.Remove(package);
        }
        if (requests.Count == 0) return;
        _addToQueue(requests);
        UpdateSummary();
        LinkCountChanged?.Invoke(LinkCount);
    }

    private void LoadFile_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Load a link file",
            Filter = "Link files (*.crawljob;*.metalink;*.meta4;*.txt;*.html;*.htm;*.url)|*.crawljob;*.metalink;*.meta4;*.txt;*.html;*.htm;*.url|All files (*.*)|*.*",
            Multiselect = true
        };
        if (dialog.ShowDialog(this) != true) return;
        foreach (var path in dialog.FileNames) LoadLinkFile(path);
    }

    /// <summary>Reads a .crawljob, text, HTML or Internet shortcut file and collects its links.</summary>
    public void LoadLinkFile(string path)
    {
        string content;
        try
        {
            if (new FileInfo(path).Length > 16 * 1024 * 1024) { FoundText.Text = $"{Path.GetFileName(path)} is larger than 16 MB and was not read."; return; }
            content = File.ReadAllText(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            FoundText.Text = $"{Path.GetFileName(path)} could not be read: {exception.Message}";
            return;
        }
        if (path.EndsWith(".metalink", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".meta4", StringComparison.OrdinalIgnoreCase))
        {
            AddMetalink(content, Path.GetFileName(path));
            return;
        }
        if (path.EndsWith(".crawljob", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                foreach (var job in CrawlJobParser.Parse(content)) AddCrawlJob(job, Path.GetFileName(path));
            }
            catch (System.Text.Json.JsonException exception)
            {
                FoundText.Text = $"{Path.GetFileName(path)} is not a valid crawljob: {exception.Message}";
            }
            return;
        }
        var count = AddFromText(content);
        FoundText.Text = $"{Path.GetFileName(path)} · {count} link{(count == 1 ? "" : "s")}";
    }

    private static DownloadRequest ToRequest(GrabbedLink link, string folder, string? machineId, string? packageName)
    {
        var name = Path.GetFileName(link.FileName);
        if (string.IsNullOrWhiteSpace(name)) name = "download";
        // A Packagizer rename uses the final file name, known only after the check.
        if (link.Packagizer is { RenameTo: { } rename } result)
        {
            var renamed = Path.GetFileName(Packagizer.Expand(rename, link.Source, name, packageName, result.Groups));
            if (!string.IsNullOrWhiteSpace(renamed)) name = renamed;
        }
        // A link resolved by a site rule downloads from its direct address and keeps the share page as referrer.
        return new DownloadRequest(link.DownloadUri, name, Path.Combine(folder, name), link.Category,
            link.DirectUri is null ? null : link.Source.AbsoluteUri, link.Size, null, machineId,
            string.IsNullOrWhiteSpace(packageName) ? null : packageName, link.Packagizer?.Priority, link.ExpectedHash);
    }

    private void RefreshMachines()
    {
        var selected = (MachineBox.SelectedItem as MachineChoice)?.MachineId;
        var choices = MachineChoice.From(_settings);
        MachineBox.ItemsSource = choices;
        MachineBox.SelectedItem = choices.FirstOrDefault(choice => choice.MachineId == selected) ?? choices[0];
    }

    private GrabbedPackage PackageFor(GrabbedLink link, string? packageName = null, string? folder = null)
    {
        var key = packageName ?? LinkCrawler.PackageNameFor(link);
        var package = _packages.FirstOrDefault(item => item.Key == key);
        if (package is not null) return package;
        package = new GrabbedPackage(key, key, string.IsNullOrWhiteSpace(folder) ? _settings.Current.FolderFor(link.Category) : folder);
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
            try
            {
                var lockedName = link.ExpectedHash is not null || link.Mirrors.Count > 0 ? link.FileName : null;
                await ResolveAndCheckAsync(link, _closing.Token);
                // A Metalink mirror list: when one address is offline, check the next one.
                foreach (var mirror in link.Mirrors)
                {
                    if (link.Status != LinkStatus.Offline || _closing.IsCancellationRequested) break;
                    link.DirectUri = mirror;
                    link.Status = LinkStatus.Checking;
                    await LinkCrawler.CheckAsync(link, _closing.Token);
                    if (link.Status != LinkStatus.Offline) link.StatusDetail = $"Using mirror {mirror.Host}";
                }
                // A name given by a Metalink wins over the one a server suggests.
                if (lockedName is not null) link.FileName = lockedName;
            }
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

    /// <summary>Applies a site rule, checks the link, and deep-crawls it when it turns out to be a web page.</summary>
    private async Task ResolveAndCheckAsync(GrabbedLink link, CancellationToken token)
    {
        if (SiteRules.RuleFor(link.Source) is { } ruleName)
        {
            link.Rule = ruleName;
            ResolvedLink? resolved = null;
            try { resolved = await SiteRules.ResolveAsync(link.Source, token); }
            catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
            {
                link.StatusDetail = $"{ruleName}: {exception.Message}";
            }
            if (resolved is { Expanded.Count: > 0 })
            {
                RemoveLink(link);
                var added = AddFromText(string.Join("\n", resolved.Expanded));
                FoundText.Text = $"{ruleName} expanded into {added} link{(added == 1 ? "" : "s")}.";
                return;
            }
            if (resolved?.Direct is { } direct)
            {
                link.DirectUri = direct;
                if (!string.IsNullOrWhiteSpace(resolved.FileName)) link.FileName = resolved.FileName;
            }
        }
        await LinkCrawler.CheckAsync(link, token);
        if (link.Size is not null && MatchingFilter(link) is { Size: not SizeCondition.Any } sizeRule)
        {
            if (sizeRule.Action == FilterAction.DoNotAdd)
            {
                RemoveLink(link);
                _filtered.Add((link.Source, null, null));
                UpdateFilteredLine();
                return;
            }
            link.Selected = false;
            link.StatusDetail = $"Unchecked by the filter \u201C{sizeRule.Name}\u201D.";
        }
        if (DeepCrawlSwitch.IsChecked != true || !link.IsPage) return;
        link.StatusDetail = "Looking for files on this page…";
        IReadOnlyList<Uri> found;
        try { found = await LinkCrawler.CrawlPageAsync(link.Source, token); }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            link.StatusDetail = $"The page could not be read: {exception.Message}";
            return;
        }
        if (found.Count == 0)
        {
            link.StatusDetail = "This is a web page and it links to no files.";
            return;
        }
        RemoveLink(link);
        var count = AddFromText(string.Join("\n", found));
        FoundText.Text = $"Deep crawl found {found.Count} file link{(found.Count == 1 ? "" : "s")} on {link.Host} · {count} new.";
    }

    private void RemoveLink(GrabbedLink link)
    {
        foreach (var package in _packages.ToArray())
        {
            if (!package.Links.Remove(link)) continue;
            if (package.Links.Count == 0) _packages.Remove(package);
            break;
        }
        UpdateSummary();
        LinkCountChanged?.Invoke(LinkCount);
    }

    private void UpdateSummary()
    {
        var links = _packages.SelectMany(package => package.Links).ToArray();
        var selected = links.Where(link => link.Selected && link.Status is not (LinkStatus.Offline or LinkStatus.NeedsBrowser)).ToArray();
        var bytes = selected.Where(link => link.Size is not null).Sum(link => link.Size!.Value);
        var offline = links.Count(link => link.Status == LinkStatus.Offline);
        var needsBrowser = links.Count(link => link.Status == LinkStatus.NeedsBrowser);
        BrowserButton.Visibility = needsBrowser > 0 ? Visibility.Visible : Visibility.Collapsed;
        BrowserButton.Content = needsBrowser == 1 ? "Open 1 in browser" : $"Open {needsBrowser} in browser";
        EmptyState.Visibility = links.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        SelectionText.Text = links.Length == 0
            ? "Nothing collected yet"
            : $"{selected.Length} of {links.Length} selected · {GrabbedLink.FormatBytes(bytes)}" +
              (offline > 0 ? $" · {offline} offline" : string.Empty) +
              (needsBrowser > 0 ? $" · {needsBrowser} need{(needsBrowser == 1 ? "s" : "")} your browser" : string.Empty);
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
                link.Visible = _search.Matches(link.FileName, link.Host, package.Name, link.StatusText, link.Category.ToString(), link.Rule);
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

    /// <summary>
    /// Opens links that need a captcha or browser check in the default browser, at most ten at a time.
    /// The browser extension captures the download once the user gets past the check.
    /// </summary>
    private void OpenInBrowser_Click(object sender, RoutedEventArgs e)
    {
        var waiting = _packages.SelectMany(package => package.Links).Where(link => link.Status == LinkStatus.NeedsBrowser).Take(10).ToArray();
        foreach (var link in waiting)
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(link.Source.AbsoluteUri) { UseShellExecute = true });
                link.StatusDetail = "Opened in your browser. Finish the check there; the download arrives through the browser extension.";
            }
            catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException)
            {
                link.StatusDetail = "Could not open the browser: " + exception.Message;
            }
        }
        FoundText.Text = waiting.Length == 1 ? "Opened 1 link in your browser." : $"Opened {waiting.Length} links in your browser.";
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
        if (LinkCount > 0 && !Safety.SuperConfirmWindow.Ask(sender as FrameworkElement, "Clear the LinkGrabber",
                $"{LinkCount} link{(LinkCount == 1 ? "" : "s")} in {_packages.Count} package{(_packages.Count == 1 ? "" : "s")} leave the list. Nothing is downloaded or deleted from disk.",
                "There is no undo; paste or crawl the links again to get them back."))
            return;
        _packages.Clear();
        _filtered.Clear();
        UpdateFilteredLine();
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
            foreach (var link in package.Links.Where(link => link.Selected && link.Status is not (LinkStatus.Offline or LinkStatus.NeedsBrowser)).ToArray())
            {
                requests.Add(ToRequest(link, folder, machineId, package.Name));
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
