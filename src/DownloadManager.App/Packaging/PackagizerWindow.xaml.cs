using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Input;
using DownloadManager.App.Settings;
using DownloadManager.App.Theme;
using DownloadManager.Core.LinkGrabber;
using PackagizerEngine = DownloadManager.Core.LinkGrabber.Packagizer;

namespace DownloadManager.App.Packaging;

/// <summary>Edits the Packagizer rules, with search, presets and a live tester for one link.</summary>
public partial class PackagizerWindow : Window
{
    private readonly SettingsStore _settings;
    private readonly ObservableCollection<PackagizerRow> _rows = [];
    private SearchMatcher _search = SearchMatcher.Everything;

    public PackagizerWindow(SettingsStore settings)
    {
        InitializeComponent();
        WindowFrame.Attach(this);
        _settings = settings;
        foreach (var rule in settings.Current.PackagizerRules) Track(PackagizerRow.From(rule));
        RuleList.ItemsSource = _rows;
        _rows.CollectionChanged += (_, _) => Refresh();
        Refresh();
    }

    private void Track(PackagizerRow row)
    {
        row.PropertyChanged += Row_PropertyChanged;
        _rows.Add(row);
    }

    private void Row_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(PackagizerRow.Visible)) Refresh();
    }

    private void Refresh()
    {
        EmptyText.Visibility = _rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        foreach (var row in _rows)
            row.Visible = _search.Matches(row.Name, row.Pattern, row.Folder, row.PackageName, row.RenameTo);
        var hidden = _rows.Count(row => !row.Visible);
        if (_rows.Count > 0 && hidden == _rows.Count) EmptyText.Text = "No rule matches the search.";
        else EmptyText.Text = "No rules yet. Add one, or start from a preset.";
        if (_rows.Count > 0 && hidden == _rows.Count) EmptyText.Visibility = Visibility.Visible;
        var problems = _rows.Count(row => row.HasPatternError);
        StatusText.Text = problems > 0
            ? $"{problems} rule{(problems == 1 ? " has" : "s have")} a pattern to fix before saving."
            : $"{_rows.Count} rule{(_rows.Count == 1 ? "" : "s")}" + (hidden > 0 ? $" · {hidden} hidden by the search" : string.Empty);
        StatusText.Foreground = (System.Windows.Media.Brush)FindResource(problems > 0 ? "WarmBrush" : "MutedBrush");
        UpdateTest();
    }

    private void UpdateTest()
    {
        var text = TestBox.Text.Trim();
        if (text.Length == 0)
        {
            TestResult.Text = "Paste a link to see which rules match and what they change.";
            return;
        }
        if (!Uri.TryCreate(text, UriKind.Absolute, out var address) || address.Scheme is not ("http" or "https" or "ftp"))
        {
            TestResult.Text = "That is not a link. Links start with http://, https:// or ftp://.";
            return;
        }
        var fileName = LinkCrawler.SuggestFileName(address);
        var rules = _rows.Where(row => !row.HasPatternError).Select(row => row.Build()).ToList();
        if (PackagizerEngine.Apply(rules, address, fileName) is not { } result)
        {
            TestResult.Text = $"No rule matches {fileName}. It keeps its own package and the LinkGrabber's folder.";
            return;
        }
        var package = result.PackageName is { } packageTemplate ? PackagizerEngine.Expand(packageTemplate, address, fileName, null, result.Groups) : null;
        var parts = new List<string> { $"Matches {string.Join(", ", result.Rules)}" };
        if (package is { Length: > 0 }) parts.Add($"package “{package}”");
        if (result.Folder is { } folder)
        {
            var expanded = PackagizerEngine.Expand(folder, address, fileName, package, result.Groups);
            parts.Add("folder " + (Path.IsPathRooted(expanded) ? expanded : Path.Combine(_settings.Current.DownloadRoot, expanded)));
        }
        if (result.RenameTo is { } rename) parts.Add("saved as " + Path.GetFileName(PackagizerEngine.Expand(rename, address, fileName, package, result.Groups)));
        if (result.Priority is { } priority) parts.Add($"{priority.ToString().ToLowerInvariant()} priority");
        if (result.AutoStart) parts.Add("starts at once");
        TestResult.Text = string.Join(" · ", parts);
    }

    private void Test_Changed(object sender, RoutedEventArgs e) => UpdateTest();

    private void Search_Changed(object sender, RoutedEventArgs e)
    {
        _search = SearchMatcher.Create(SearchBox.Text, RegexToggle.IsChecked == true);
        Refresh();
    }

    private void AddRule_Click(object sender, RoutedEventArgs e)
    {
        if (SearchBox.Text.Length > 0) SearchBox.Text = string.Empty;
        Track(new PackagizerRow { Name = $"Rule {_rows.Count + 1}" });
    }

    private void Preset_Click(object sender, RoutedEventArgs e)
    {
        var row = ((sender as FrameworkElement)?.Tag as string) switch
        {
            "videos" => new PackagizerRow { Name = "Videos", Pattern = @"\.(mp4|mkv|avi|mov|webm)$", MatchIndex = 0, Folder = "Videos" },
            "iso" => new PackagizerRow { Name = "Disk images", Pattern = @"\.(iso|img)$", MatchIndex = 0, Folder = "ISO", PriorityIndex = 4 },
            "host" => new PackagizerRow { Name = "One package per host", Pattern = ".", MatchIndex = 1, PackageName = "{host}" },
            "season" => new PackagizerRow { Name = "Episodes by season", Pattern = @"S(\d{2})E\d{2}", MatchIndex = 0, PackageName = "Season {1}", Folder = @"TV\Season {1}" },
            _ => null
        };
        if (row is null) return;
        if (SearchBox.Text.Length > 0) SearchBox.Text = string.Empty;
        Track(row);
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not PackagizerRow row) return;
        row.PropertyChanged -= Row_PropertyChanged;
        _rows.Remove(row);
    }

    private void MoveUp_Click(object sender, RoutedEventArgs e) => Move(sender, -1);

    private void MoveDown_Click(object sender, RoutedEventArgs e) => Move(sender, 1);

    private void Move(object sender, int offset)
    {
        if ((sender as FrameworkElement)?.Tag is not PackagizerRow row) return;
        var index = _rows.IndexOf(row);
        var target = index + offset;
        if (target >= 0 && target < _rows.Count) _rows.Move(index, target);
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (_rows.FirstOrDefault(row => row.HasPatternError) is { } broken)
        {
            StatusText.Text = $"The rule “{broken.Name}” has a pattern that is not valid: {broken.PatternError}";
            Motion.Shake(StatusText);
            return;
        }
        _settings.Save(_settings.Current with { PackagizerRules = _rows.Select(row => row.Build()).ToArray() });
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) return;
        switch (e.Key)
        {
            case Key.S: Save_Click(this, e); e.Handled = true; break;
            case Key.N: AddRule_Click(this, e); e.Handled = true; break;
            case Key.F: SearchBox.Focus(); SearchBox.SelectAll(); e.Handled = true; break;
        }
    }
}
