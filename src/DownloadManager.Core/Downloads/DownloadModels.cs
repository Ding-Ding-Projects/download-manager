using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace DownloadManager.Core.Downloads;

public enum DownloadCategory
{
    Software,
    Video,
    Audio,
    Documents,
    Archives,
    Images,
    Other
}

/// <summary>Queue priority, like JDownloader's download priorities. Higher priorities take free slots first.</summary>
public enum DownloadPriority
{
    Highest,
    High,
    Normal,
    Low
}

public enum DownloadState
{
    Queued,
    Downloading,
    Paused,
    Completed,
    Failed,
    Canceled,
    Deferred
}

public sealed record DownloadCandidate(
    Uri Source,
    string FileName,
    string? ContentType = null,
    long? ExpectedBytes = null,
    string? Referrer = null);

public sealed record DownloadRequest(
    Uri Source,
    string FileName,
    string Destination,
    DownloadCategory Category,
    string? Referrer = null,
    long? ExpectedBytes = null,
    DateTimeOffset? NotBefore = null,
    string? MachineId = null,
    string? PackageName = null,
    DownloadPriority? Priority = null,
    string? ExpectedHash = null);

public sealed class DownloadItem : INotifyPropertyChanged
{
    private DownloadRequest _request;
    private long? _speedLimit;
    private DownloadState _state = DownloadState.Queued;
    private long _receivedBytes;
    private long? _totalBytes;
    private double _bytesPerSecond;
    private string? _error;
    private string? _retryStatus;
    private IReadOnlyList<double> _chunkProgress = [];
    private string? _extractionStatus;
    private DownloadPriority _priority = DownloadPriority.Normal;
    private string? _verification;

    public DownloadItem(DownloadRequest request, Guid? id = null, DateTimeOffset? createdAt = null,
        DownloadState state = DownloadState.Queued, long receivedBytes = 0, long? totalBytes = null, string? error = null)
    {
        _request = request;
        Id = id ?? Guid.NewGuid();
        CreatedAt = createdAt ?? DateTimeOffset.Now;
        _state = state;
        _receivedBytes = Math.Max(0, receivedBytes);
        _totalBytes = totalBytes ?? request.ExpectedBytes;
        _error = error;
        _priority = request.Priority ?? DownloadPriority.Normal;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public Guid Id { get; }
    public DownloadRequest Request => _request;

    /// <summary>This download's own speed cap in bytes per second, or null for none. Other limits still apply.</summary>
    public long? SpeedLimitBytesPerSecond
    {
        get => _speedLimit;
        internal set
        {
            Set(ref _speedLimit, value is > 0 ? value : null);
            Limiter.SetLimit(value is > 0 ? value.Value : 0);
            OnPropertyChanged(nameof(SpeedLimitText));
        }
    }

    public string SpeedLimitText => _speedLimit is { } limit ? $"Limited to {FormatBytes(limit)}/s" : string.Empty;

    internal GlobalRateLimiter Limiter { get; } = new();

    /// <summary>Gives a download that has not started yet a new file name in the same folder.</summary>
    internal void Rename(string fileName)
    {
        var folder = Path.GetDirectoryName(_request.Destination) ?? string.Empty;
        _request = _request with { FileName = fileName, Destination = Path.Combine(folder, fileName) };
        OnPropertyChanged(nameof(FileName));
        OnPropertyChanged(nameof(Destination));
        OnPropertyChanged(nameof(Request));
    }
    public string FileName => _request.FileName;
    public Uri Source => _request.Source;
    public string SourceHost => _request.Source.Host;
    public string Destination => _request.Destination;
    public DownloadCategory Category => _request.Category;
    /// <summary>The package this file was grabbed in, or null for a single download.</summary>
    public string? PackageName => string.IsNullOrWhiteSpace(_request.PackageName) ? null : _request.PackageName;
    /// <summary>The name the queue groups this file under.</summary>
    public string PackageLabel => PackageName ?? "Single downloads";
    public DateTimeOffset CreatedAt { get; }
    public DownloadState State { get => _state; internal set => Set(ref _state, value); }
    public long ReceivedBytes { get => _receivedBytes; internal set => Set(ref _receivedBytes, value); }
    public long? TotalBytes { get => _totalBytes; internal set => Set(ref _totalBytes, value); }
    public double BytesPerSecond { get => _bytesPerSecond; internal set => Set(ref _bytesPerSecond, value); }
    public string? Error { get => _error; internal set => Set(ref _error, value); }
    public string? RetryStatus { get => _retryStatus; internal set => Set(ref _retryStatus, value); }
    /// <summary>Completion of each byte-range chunk from 0 to 1; empty when the transfer uses one connection.</summary>
    public IReadOnlyList<double> ChunkProgress { get => _chunkProgress; internal set => Set(ref _chunkProgress, value); }
    /// <summary>What automatic extraction is doing with this file, or null when it is not an archive.</summary>
    public string? ExtractionStatus { get => _extractionStatus; internal set => Set(ref _extractionStatus, value); }
    public DownloadPriority Priority { get => _priority; internal set => Set(ref _priority, value); }
    /// <summary>The checksum check result, or null when no checksum file covers this download.</summary>
    public string? Verification { get => _verification; internal set => Set(ref _verification, value); }
    public double? Progress => TotalBytes is > 0 ? Math.Clamp((double)ReceivedBytes / TotalBytes.Value, 0, 1) : null;
    public string ProgressText => Progress is { } value ? $"{value:P0}" : "Size unknown";
    public string SizeText => TotalBytes is { } total
        ? $"{FormatBytes(ReceivedBytes)} of {FormatBytes(total)}"
        : $"{FormatBytes(ReceivedBytes)} received";
    public string RateText => BytesPerSecond > 0 ? $"{FormatBytes((long)BytesPerSecond)}/s" : "Waiting for data";
    public string RemainingText => Remaining is { } remaining
        ? $"About {(int)remaining.TotalMinutes:00}:{remaining.Seconds:00} remaining"
        : "Time remaining unknown";
    public TimeSpan? Remaining => TotalBytes is { } total && total > ReceivedBytes && BytesPerSecond > 0
        ? TimeSpan.FromSeconds((total - ReceivedBytes) / BytesPerSecond)
        : null;

    private void OnPropertyChanged(string propertyName) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    private void Set<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        if (propertyName is nameof(ReceivedBytes) or nameof(TotalBytes) or nameof(BytesPerSecond))
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Progress)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Remaining)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ProgressText)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SizeText)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(RateText)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(RemainingText)));
        }
    }

    private static string FormatBytes(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        var value = (double)Math.Max(0, bytes);
        var unit = 0;
        while (value >= 1024 && unit < units.Length - 1) { value /= 1024; unit++; }
        return $"{value:0.##} {units[unit]}";
    }
}
