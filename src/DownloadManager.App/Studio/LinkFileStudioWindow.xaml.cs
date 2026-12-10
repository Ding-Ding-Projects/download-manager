using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DownloadManager.App.Settings;
using DownloadManager.App.Theme;
using DownloadManager.Core.LinkGrabber;
using Microsoft.Win32;

namespace DownloadManager.App.Studio;

/// <summary>
/// Builds .crawljob files and plain link files from jobs the user edits, with a live preview of the file.
/// Files can be saved anywhere, written into the watched folder, or handed to the LinkGrabber directly.
/// </summary>
public partial class LinkFileStudioWindow : Window
{
    private readonly SettingsStore _settings;
    private readonly Action<IReadOnlyList<CrawlJob>> _sendToGrabber;
    private readonly ObservableCollection<StudioJob> _jobs = [];
    private readonly ICollectionView _view;
    private SearchMatcher _search = SearchMatcher.Everything;
    private string? _currentPath;

    public LinkFileStudioWindow(SettingsStore settings, Action<IReadOnlyList<CrawlJob>> sendToGrabber)
    {
        InitializeComponent();
        WindowFrame.Attach(this);
        _settings = settings;
        _sendToGrabber = sendToGrabber;
        _view = System.Windows.Data.CollectionViewSource.GetDefaultView(_jobs);
        _view.Filter = item => item is StudioJob job && _search.Matches(job.Title, job.Links, job.DownloadFolder, job.Comment, job.FileName);
        JobList.ItemsSource = _view;
        FormatBox.SelectedIndex = 0;
        AddJob(new StudioJob());
        Loaded += (_, _) =>
        {
            Motion.Cascade(JobsCard, EditorCard, PreviewCard);
            LinksBox.Focus();
        };
    }

    private LinkFileFormat Format =>
        (FormatBox.SelectedItem as ComboBoxItem)?.Tag is string tag && Enum.TryParse<LinkFileFormat>(tag, out var format) ? format : LinkFileFormat.CrawlJobJson;

    private StudioJob? Selected => JobList.SelectedItem as StudioJob;

    /// <summary>Opens the studio with the given links already in its first job.</summary>
    public void Prefill(string links, string? packageName = null)
    {
        var job = Selected ?? AddJob(new StudioJob());
        job.Links = links;
        if (packageName is not null) job.PackageName = packageName;
    }

    /// <summary>Replaces the studio's jobs with the given ones, for example the LinkGrabber's packages.</summary>
    public void LoadJobs(IReadOnlyList<CrawlJob> jobs, string source)
    {
        foreach (var job in _jobs.ToArray()) Detach(job);
        _jobs.Clear();
        _currentPath = null;
        foreach (var job in jobs) AddJob(StudioJob.From(job));
        if (_jobs.Count == 0) AddJob(new StudioJob());
        JobList.SelectedIndex = 0;
        SetStatus($"{jobs.Count} job{(jobs.Count == 1 ? "" : "s")} from {source} · not saved yet", false);
    }

    public void LoadFile(string path)
    {
        string content;
        try
        {
            if (new FileInfo(path).Length > 16 * 1024 * 1024) { SetStatus($"{Path.GetFileName(path)} is larger than 16 MB and was not opened.", true); return; }
            content = File.ReadAllText(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            SetStatus($"{Path.GetFileName(path)} could not be read: {exception.Message}", true);
            return;
        }

        IReadOnlyList<CrawlJob> jobs;
        var extension = Path.GetExtension(path).ToLowerInvariant();
        try
        {
            jobs = extension == ".crawljob"
                ? CrawlJobParser.Parse(content)
                : [new CrawlJob { Text = string.Join("\n", LinkCrawler.ExtractLinks(content).Select(uri => uri.AbsoluteUri)), PackageName = Path.GetFileNameWithoutExtension(path) }];
        }
        catch (System.Text.Json.JsonException exception)
        {
            SetStatus($"{Path.GetFileName(path)} is not a valid crawljob: {exception.Message}", true);
            return;
        }
        if (jobs.Count == 0 || jobs.All(job => string.IsNullOrWhiteSpace(job.Text)))
        {
            SetStatus($"{Path.GetFileName(path)} holds no links.", true);
            return;
        }

        foreach (var job in _jobs.ToArray()) Detach(job);
        _jobs.Clear();
        foreach (var job in jobs) AddJob(StudioJob.From(job));
        JobList.SelectedIndex = 0;
        _currentPath = path;
        FormatBox.SelectedIndex = extension switch
        {
            ".crawljob" => content.TrimStart('﻿', ' ', '\t', '\r', '\n').StartsWith('[') ? 0 : 1,
            ".txt" => 2,
            ".html" or ".htm" => 3,
            ".url" => 4,
            _ => 0
        };
        SetStatus($"Opened {Path.GetFileName(path)} · {jobs.Count} job{(jobs.Count == 1 ? "" : "s")}", false);
    }

    private StudioJob AddJob(StudioJob job, int? index = null)
    {
        job.PropertyChanged += Job_PropertyChanged;
        if (index is { } at) _jobs.Insert(at, job); else _jobs.Add(job);
        JobList.SelectedItem = job;
        Refresh();
        return job;
    }

    private void Detach(StudioJob job) => job.PropertyChanged -= Job_PropertyChanged;

    private void Job_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(StudioJob.Links) or nameof(StudioJob.PackageName) or nameof(StudioJob.DownloadFolder)
            or nameof(StudioJob.FileName) or nameof(StudioJob.Comment) or nameof(StudioJob.Passwords) or nameof(StudioJob.Enabled)
            or nameof(StudioJob.AutoStart) or nameof(StudioJob.AutoConfirm) or nameof(StudioJob.DeepAnalyse))
            Refresh();
    }

    private void Refresh()
    {
        Editor.DataContext = Selected;
        Editor.IsEnabled = Selected is not null;
        JobCountText.Text = _jobs.Count == 1 ? "1 job" : $"{_jobs.Count} jobs";

        if (Selected is { } job)
        {
            var count = job.LinkCount;
            LinkCountText.Text = job.HasProblem
                ? "No link found in this text. Links start with http://, https:// or ftp://."
                : count == 0 ? "Paste links, or text that contains them." : $"{count} link{(count == 1 ? "" : "s")} in this job";
            LinkCountText.Foreground = (System.Windows.Media.Brush)FindResource(job.HasProblem ? "WarmBrush" : "MutedBrush");
        }

        var jobs = _jobs.Select(item => item.ToCrawlJob()).ToList();
        PreviewBox.Text = LinkFileWriter.Write(jobs, Format);
        var linkTotal = jobs.Sum(item => LinkFileWriter.Links(item).Count);
        FormatNote.Text = Format switch
        {
            LinkFileFormat.CrawlJobJson => "Keeps every job setting. JDownloader and this app read it from a watched folder.",
            LinkFileFormat.CrawlJobProperties => "Keeps every job setting in the older key=value form. Each job's links share one line.",
            LinkFileFormat.LinkList => "Links only, one per line. Package names become # comment lines.",
            LinkFileFormat.HtmlPage => "A page that lists every link, grouped by package, for a browser or another download manager.",
            _ => linkTotal > 1 ? $"A shortcut holds one address, so {linkTotal - 1} other link{(linkTotal == 2 ? " is" : "s are")} left out." : "A shortcut that opens the link."
        };
        WatchButton.IsEnabled = Format is LinkFileFormat.CrawlJobJson or LinkFileFormat.CrawlJobProperties;
        if (_currentPath is null && linkTotal > 0) StatusText.Text = $"{linkTotal} link{(linkTotal == 1 ? "" : "s")} in {_jobs.Count} job{(_jobs.Count == 1 ? "" : "s")} · not saved yet";
    }

    private void SetStatus(string text, bool problem)
    {
        StatusText.Text = text;
        StatusText.Foreground = (System.Windows.Media.Brush)FindResource(problem ? "WarmBrush" : "MutedBrush");
        if (problem) Motion.Shake(StatusText);
    }

    /// <summary>The jobs worth writing; empty jobs are dropped. Returns null and explains when nothing is left.</summary>
    private List<CrawlJob>? JobsToWrite()
    {
        var jobs = _jobs.Where(job => job.LinkCount > 0).Select(job => job.ToCrawlJob()).ToList();
        if (jobs.Count > 0) return jobs;
        SetStatus("Add at least one link first.", true);
        LinksBox.Focus();
        return null;
    }

    private string SuggestedName()
    {
        var name = _jobs.Select(job => job.PackageName.Trim()).FirstOrDefault(value => value.Length > 0) ?? "links";
        foreach (var invalid in Path.GetInvalidFileNameChars()) name = name.Replace(invalid, '-');
        return name;
    }

    private bool WriteFile(string path, IReadOnlyList<CrawlJob> jobs)
    {
        try
        {
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            // Write beside the target and move it in, so a watched folder never sees half a file.
            var temporary = path + ".partial";
            File.WriteAllText(temporary, LinkFileWriter.Write(jobs, Format), new UTF8Encoding(false));
            File.Move(temporary, path, overwrite: true);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            SetStatus($"Could not save {Path.GetFileName(path)}: {exception.Message}", true);
            return false;
        }
    }

    private void SaveAs_Click(object sender, RoutedEventArgs e)
    {
        if (JobsToWrite() is not { } jobs) return;
        var extension = LinkFileWriter.Extension(Format);
        var dialog = new SaveFileDialog
        {
            Title = "Save the link file",
            FileName = SuggestedName() + extension,
            DefaultExt = extension,
            Filter = $"{extension.TrimStart('.').ToUpperInvariant()} file (*{extension})|*{extension}|All files (*.*)|*.*",
            InitialDirectory = _currentPath is null ? string.Empty : Path.GetDirectoryName(_currentPath) ?? string.Empty
        };
        if (dialog.ShowDialog(this) != true) return;
        if (!WriteFile(dialog.FileName, jobs)) return;
        _currentPath = dialog.FileName;
        SetStatus($"Saved {Path.GetFileName(dialog.FileName)} · {jobs.Count} job{(jobs.Count == 1 ? "" : "s")}", false);
    }

    private void SaveToWatch_Click(object sender, RoutedEventArgs e)
    {
        if (JobsToWrite() is not { } jobs) return;
        var folder = _settings.Current.EffectiveFolderWatchPath;
        var path = Path.Combine(folder, $"{SuggestedName()}-{DateTime.Now:yyyyMMdd-HHmmss}.crawljob");
        if (!WriteFile(path, jobs)) return;
        SetStatus(_settings.Current.FolderWatchEnabled
            ? $"Saved to the watch folder as {Path.GetFileName(path)}. The LinkGrabber picks it up within a few seconds."
            : $"Saved to {folder}. Folder watch is off in Settings, so turn it on to pick the file up.", !_settings.Current.FolderWatchEnabled);
    }

    private void SendToGrabber_Click(object sender, RoutedEventArgs e)
    {
        if (JobsToWrite() is not { } jobs) return;
        var enabled = jobs.Where(job => job.Enabled).ToList();
        if (enabled.Count == 0) { SetStatus("Every job is disabled. Turn one on to send it.", true); return; }
        _sendToGrabber(enabled);
        SetStatus($"Sent {enabled.Count} job{(enabled.Count == 1 ? "" : "s")} to the LinkGrabber.", false);
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        if (JobsToWrite() is null) return;
        try
        {
            Clipboard.SetText(PreviewBox.Text);
            SetStatus("Copied the file's text.", false);
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            SetStatus("The clipboard is busy. Try again.", true);
        }
    }

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Open a link file",
            Filter = "Link files (*.crawljob;*.txt;*.html;*.htm;*.url)|*.crawljob;*.txt;*.html;*.htm;*.url|All files (*.*)|*.*"
        };
        if (dialog.ShowDialog(this) == true) LoadFile(dialog.FileName);
    }

    private void NewFile_Click(object sender, RoutedEventArgs e)
    {
        foreach (var job in _jobs.ToArray()) Detach(job);
        _jobs.Clear();
        _currentPath = null;
        AddJob(new StudioJob());
        SetStatus("New file.", false);
    }

    private void BrowseFolder_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } job) return;
        var dialog = new OpenFolderDialog { Title = "Choose the download folder for this job" };
        if (Directory.Exists(job.DownloadFolder)) dialog.InitialDirectory = job.DownloadFolder;
        if (dialog.ShowDialog(this) == true) job.DownloadFolder = dialog.FolderName;
    }

    private void AddJob_Click(object sender, RoutedEventArgs e)
    {
        ClearSearch();
        AddJob(new StudioJob());
        LinksBox.Focus();
    }

    private void DuplicateJob_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } job) return;
        ClearSearch();
        AddJob(job.Copy(), _jobs.IndexOf(job) + 1);
    }

    private void RemoveJob_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } job) return;
        var index = _jobs.IndexOf(job);
        Detach(job);
        _jobs.Remove(job);
        if (_jobs.Count == 0) AddJob(new StudioJob());
        else JobList.SelectedItem = _jobs[Math.Min(index, _jobs.Count - 1)];
        Refresh();
    }

    private void MoveUp_Click(object sender, RoutedEventArgs e) => Move(-1);

    private void MoveDown_Click(object sender, RoutedEventArgs e) => Move(1);

    private void Move(int offset)
    {
        if (Selected is not { } job) return;
        var index = _jobs.IndexOf(job);
        var target = index + offset;
        if (target < 0 || target >= _jobs.Count) return;
        _jobs.Move(index, target);
        JobList.SelectedItem = job;
        Refresh();
    }

    private void ClearSearch()
    {
        if (JobSearchBox.Text.Length > 0) JobSearchBox.Text = string.Empty;
    }

    private void JobList_SelectionChanged(object sender, SelectionChangedEventArgs e) => Refresh();

    private void Format_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (PreviewBox is not null) Refresh();
    }

    private void JobSearch_Changed(object sender, RoutedEventArgs e)
    {
        _search = SearchMatcher.Create(JobSearchBox.Text, JobRegexToggle.IsChecked == true);
        JobSearchError.Text = _search.Error ?? string.Empty;
        JobSearchError.Visibility = _search.Error is null ? Visibility.Collapsed : Visibility.Visible;
        _view.Refresh();
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files) LoadFile(files[0]);
        else if (e.Data.GetData(DataFormats.UnicodeText) is string text && Selected is { } job)
            job.Links = string.IsNullOrWhiteSpace(job.Links) ? text : job.Links.TrimEnd() + Environment.NewLine + text;
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var control = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        var shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        if (!control) return;
        switch (e.Key)
        {
            case Key.S: SaveAs_Click(this, e); e.Handled = true; break;
            case Key.O: Open_Click(this, e); e.Handled = true; break;
            case Key.N: AddJob_Click(this, e); e.Handled = true; break;
            case Key.F when !shift: JobSearchBox.Focus(); JobSearchBox.SelectAll(); e.Handled = true; break;
            case Key.C when shift: Copy_Click(this, e); e.Handled = true; break;
        }
    }
}
