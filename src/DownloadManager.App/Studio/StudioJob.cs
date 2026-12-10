using System.ComponentModel;
using System.Runtime.CompilerServices;
using DownloadManager.Core.LinkGrabber;

namespace DownloadManager.App.Studio;

/// <summary>One editable job in the link file studio; it becomes one crawljob entry or one package of links.</summary>
public sealed class StudioJob : INotifyPropertyChanged
{
    private string _links = string.Empty;
    private string _packageName = string.Empty;
    private string _downloadFolder = string.Empty;
    private string _fileName = string.Empty;
    private string _comment = string.Empty;
    private string _passwords = string.Empty;
    private bool _enabled = true;
    private bool _autoStart;
    private bool _autoConfirm;
    private bool _deepAnalyse;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Links { get => _links; set => Set(ref _links, value); }
    public string PackageName { get => _packageName; set => Set(ref _packageName, value); }
    public string DownloadFolder { get => _downloadFolder; set => Set(ref _downloadFolder, value); }
    public string FileName { get => _fileName; set => Set(ref _fileName, value); }
    public string Comment { get => _comment; set => Set(ref _comment, value); }
    public string Passwords { get => _passwords; set => Set(ref _passwords, value); }
    public bool Enabled { get => _enabled; set => Set(ref _enabled, value); }
    public bool AutoStart { get => _autoStart; set => Set(ref _autoStart, value); }
    public bool AutoConfirm { get => _autoConfirm; set => Set(ref _autoConfirm, value); }
    public bool DeepAnalyse { get => _deepAnalyse; set => Set(ref _deepAnalyse, value); }

    /// <summary>How many links the job's text holds.</summary>
    public int LinkCount => LinkCrawler.ExtractLinks(_links).Count;

    public string Title => string.IsNullOrWhiteSpace(_packageName) ? "Untitled job" : _packageName.Trim();

    public string Summary
    {
        get
        {
            var count = LinkCount;
            var parts = new List<string> { count == 1 ? "1 link" : $"{count} links" };
            if (_autoStart) parts.Add("auto start");
            if (!_enabled) parts.Add("disabled");
            if (!string.IsNullOrWhiteSpace(_downloadFolder)) parts.Add(_downloadFolder.Trim());
            return string.Join(" · ", parts);
        }
    }

    /// <summary>Text that is not empty but holds no link the LinkGrabber would collect.</summary>
    public bool HasProblem => !string.IsNullOrWhiteSpace(_links) && LinkCount == 0;

    public CrawlJob ToCrawlJob() => new()
    {
        Text = _links.Trim(),
        PackageName = Blank(_packageName),
        DownloadFolder = Blank(_downloadFolder),
        FileName = Blank(_fileName),
        Comment = Blank(_comment),
        Enabled = _enabled,
        AutoStart = _autoStart,
        AutoConfirm = _autoConfirm,
        DeepAnalyse = _deepAnalyse ? true : null,
        ExtractPasswords = _passwords.Split('\n').Select(line => line.Trim()).Where(line => line.Length > 0).Distinct(StringComparer.Ordinal).ToArray()
    };

    public static StudioJob From(CrawlJob job) => new()
    {
        _links = string.Join(Environment.NewLine, LinkFileWriter.Links(job)),
        _packageName = job.PackageName ?? string.Empty,
        _downloadFolder = job.DownloadFolder ?? string.Empty,
        _fileName = job.FileName ?? string.Empty,
        _comment = job.Comment ?? string.Empty,
        _passwords = string.Join(Environment.NewLine, job.ExtractPasswords),
        _enabled = job.Enabled,
        _autoStart = job.AutoStart,
        _autoConfirm = job.AutoConfirm,
        _deepAnalyse = job.DeepAnalyse == true
    };

    public StudioJob Copy()
    {
        var copy = From(ToCrawlJob());
        if (PackageName.Trim().Length > 0) copy.PackageName = PackageName.Trim() + " copy";
        return copy;
    }

    private static string? Blank(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Title)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Summary)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(LinkCount)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasProblem)));
    }
}
