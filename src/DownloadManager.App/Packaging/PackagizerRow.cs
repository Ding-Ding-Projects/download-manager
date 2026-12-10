using System.ComponentModel;
using System.Runtime.CompilerServices;
using DownloadManager.Core.Downloads;
using DownloadManager.Core.LinkGrabber;

namespace DownloadManager.App.Packaging;

/// <summary>An editable Packagizer rule.</summary>
public sealed class PackagizerRow : INotifyPropertyChanged
{
    private string _name = "New rule";
    private bool _enabled = true;
    private string _pattern = string.Empty;
    private int _matchIndex = (int)PackagizerMatch.Either;
    private string _folder = string.Empty;
    private string _packageName = string.Empty;
    private string _renameTo = string.Empty;
    private int _priorityIndex;
    private bool _autoStart;
    private bool _visible = true;

    public event PropertyChangedEventHandler? PropertyChanged;

    public static string[] MatchOptions { get; } = ["File name", "Address", "File name or address"];
    public static string[] PriorityOptions { get; } = ["Keep", "Highest", "High", "Normal", "Low"];

    public string Name { get => _name; set => Set(ref _name, value); }
    public bool Enabled { get => _enabled; set => Set(ref _enabled, value); }
    public string Pattern { get => _pattern; set { Set(ref _pattern, value); Raise(nameof(PatternError)); Raise(nameof(HasPatternError)); } }
    public int MatchIndex { get => _matchIndex; set => Set(ref _matchIndex, value); }
    public string Folder { get => _folder; set => Set(ref _folder, value); }
    public string PackageName { get => _packageName; set => Set(ref _packageName, value); }
    public string RenameTo { get => _renameTo; set => Set(ref _renameTo, value); }
    public int PriorityIndex { get => _priorityIndex; set => Set(ref _priorityIndex, value); }
    public bool AutoStart { get => _autoStart; set => Set(ref _autoStart, value); }
    public bool Visible { get => _visible; set => Set(ref _visible, value); }

    public string? PatternError => Build().PatternError;
    public bool HasPatternError => PatternError is not null;

    public PackagizerRule Build() => new(
        string.IsNullOrWhiteSpace(_name) ? "Rule" : _name.Trim(),
        _enabled,
        _pattern.Trim(),
        (PackagizerMatch)Math.Clamp(_matchIndex, 0, 2),
        Blank(_folder),
        Blank(_packageName),
        Blank(_renameTo),
        _priorityIndex switch
        {
            1 => DownloadPriority.Highest,
            2 => DownloadPriority.High,
            3 => DownloadPriority.Normal,
            4 => DownloadPriority.Low,
            _ => null
        },
        _autoStart);

    public static PackagizerRow From(PackagizerRule rule) => new()
    {
        _name = rule.Name,
        _enabled = rule.Enabled,
        _pattern = rule.Pattern,
        _matchIndex = (int)rule.MatchOn,
        _folder = rule.Folder ?? string.Empty,
        _packageName = rule.PackageName ?? string.Empty,
        _renameTo = rule.RenameTo ?? string.Empty,
        _priorityIndex = rule.Priority switch
        {
            DownloadPriority.Highest => 1,
            DownloadPriority.High => 2,
            DownloadPriority.Normal => 3,
            DownloadPriority.Low => 4,
            _ => 0
        },
        _autoStart = rule.AutoStart
    };

    private static string? Blank(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        Raise(name);
    }

    private void Raise(string? name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
