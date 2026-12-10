using System.Text.Json;

namespace DownloadManager.Core.Downloads;

internal sealed class DownloadQueueStore
{
    private const int CurrentVersion = 1;
    private readonly string _path;
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private bool _loadFailed;

    public DownloadQueueStore(string? path = null)
    {
        _path = path ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DownloadManager", "download-queue.json");
    }

    public string? LoadError { get; private set; }

    public IReadOnlyList<DownloadItem> Load()
    {
        if (!File.Exists(_path)) return [];
        try
        {
            var document = JsonSerializer.Deserialize<QueueDocument>(File.ReadAllText(_path), JsonOptions)
                ?? throw new InvalidDataException("The saved queue is empty or invalid.");
            if (document.Version != CurrentVersion)
                throw new InvalidDataException($"Saved queue version {document.Version} is not supported.");
            if (document.Items is null) throw new InvalidDataException("The saved queue has no item list.");
            if (document.Items.Any(item => item is null))
                throw new InvalidDataException("The saved queue contains an empty item.");

            var items = document.Items.Select(ToItem).ToArray();
            if (items.Select(item => item.Id).Distinct().Count() != items.Length)
                throw new InvalidDataException("The saved queue contains duplicate item identifiers.");
            return items;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or ArgumentException)
        {
            _loadFailed = true;
            LoadError = $"The saved download queue could not be restored: {ex.Message} The original file was preserved at its current location.";
            return [];
        }
    }

    public async Task SaveAsync(IReadOnlyCollection<DownloadItem> items, CancellationToken cancellationToken = default)
    {
        if (_loadFailed)
            throw new InvalidDataException("The saved queue was not changed because its existing data could not be read.");
        var directory = Path.GetDirectoryName(_path)!;
        Directory.CreateDirectory(directory);
        var temporary = _path + ".tmp";
        var rows = items.Select(FromItem).ToArray();
        await using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None,
                         16 * 1024, FileOptions.Asynchronous | FileOptions.WriteThrough))
        {
            await JsonSerializer.SerializeAsync(stream, new QueueDocument(CurrentVersion, rows), JsonOptions, cancellationToken).ConfigureAwait(false);
            await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            stream.Flush(flushToDisk: true);
        }

        File.Move(temporary, _path, overwrite: true);
    }

    private static QueueRow FromItem(DownloadItem item)
    {
        var state = item.State == DownloadState.Downloading ? DownloadState.Queued : item.State;
        var partialPath = item.Destination + ".download-manager-part";
        var received = File.Exists(partialPath) ? new FileInfo(partialPath).Length : item.ReceivedBytes;
        return new QueueRow(item.Id, item.Source.AbsoluteUri, item.FileName, item.Destination, item.Category,
            item.Request.Referrer, item.Request.ExpectedBytes, item.Request.NotBefore, item.CreatedAt, state,
            Math.Max(0, received), item.TotalBytes, state == DownloadState.Failed ? "The previous transfer failed. Review the destination and retry." : null,
            item.Request.MachineId, item.Priority, item.Request.PackageName, item.Request.ExpectedHash, item.SpeedLimitBytesPerSecond);
    }

    private static DownloadItem ToItem(QueueRow row)
    {
        if (!Uri.TryCreate(row.Source, UriKind.Absolute, out var source) || source.Scheme is not ("http" or "https"))
            throw new InvalidDataException("A saved queue item has an invalid source address.");
        if (row.Id == Guid.Empty || string.IsNullOrWhiteSpace(row.FileName) || string.IsNullOrWhiteSpace(row.Destination) ||
            !Enum.IsDefined(row.Category) || !Enum.IsDefined(row.State) || row.ReceivedBytes < 0 ||
            row.TotalBytes is < 0 || row.ExpectedBytes is < 0)
            throw new InvalidDataException("A saved queue item contains invalid values.");
        var request = new DownloadRequest(source, row.FileName, row.Destination, row.Category, row.Referrer,
            row.ExpectedBytes, row.NotBefore, row.MachineId, row.PackageName, null, row.ExpectedHash);
        var item = new DownloadItem(request, row.Id, row.CreatedAt, row.State, row.ReceivedBytes, row.TotalBytes, row.Error);
        if (row.Priority is { } priority && Enum.IsDefined(priority)) item.Priority = priority;
        if (row.SpeedLimit is > 0) item.SpeedLimitBytesPerSecond = row.SpeedLimit;
        return item;
    }

    private sealed record QueueDocument(int Version, QueueRow[]? Items);
    private sealed record QueueRow(Guid Id, string Source, string FileName, string Destination, DownloadCategory Category,
        string? Referrer, long? ExpectedBytes, DateTimeOffset? NotBefore, DateTimeOffset CreatedAt,
        DownloadState State, long ReceivedBytes, long? TotalBytes, string? Error, string? MachineId = null, DownloadPriority? Priority = null,
        string? PackageName = null, string? ExpectedHash = null, long? SpeedLimit = null);
}
