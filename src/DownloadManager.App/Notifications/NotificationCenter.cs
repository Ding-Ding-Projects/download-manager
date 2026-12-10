using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DownloadManager.App.Notifications;

public enum NoticeKind
{
    Info,
    Success,
    Warning,
    Error
}

public sealed class Notice : INotifyPropertyChanged
{
    private bool _read;

    public Guid Id { get; init; } = Guid.NewGuid();
    public DateTimeOffset Time { get; init; } = DateTimeOffset.Now;
    public NoticeKind Kind { get; init; }
    public string Message { get; init; } = string.Empty;

    public bool Read
    {
        get => _read;
        set
        {
            if (_read == value) return;
            _read = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Read)));
        }
    }

    [JsonIgnore] public string KindLabel => Kind switch { NoticeKind.Success => "Done", NoticeKind.Warning => "Warning", NoticeKind.Error => "Problem", _ => "Info" };
    [JsonIgnore] public string Glyph => Kind switch { NoticeKind.Success => "", NoticeKind.Warning => "", NoticeKind.Error => "", _ => "" };
    [JsonIgnore] public string TimeText => Time.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");

    /// <summary>Warnings and problems stay on screen until they are dismissed.</summary>
    [JsonIgnore] public bool Persistent => Kind is NoticeKind.Warning or NoticeKind.Error;

    public event PropertyChangedEventHandler? PropertyChanged;
}

/// <summary>
/// Keeps every message the app shows, newest first, so a toast that disappeared can be found again.
/// The history is saved under local app data and holds at most 500 messages.
/// </summary>
public sealed class NotificationCenter : INotifyPropertyChanged
{
    private const int Limit = 500;
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false, Converters = { new JsonStringEnumConverter() } };
    private readonly string _path;

    public static NotificationCenter Instance { get; } = new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DownloadManager", "notifications.json"));

    private NotificationCenter(string path)
    {
        _path = path;
        try
        {
            if (File.Exists(path) && JsonSerializer.Deserialize<List<Notice>>(File.ReadAllText(path), Json) is { } saved)
                foreach (var notice in saved.Take(Limit)) Items.Add(notice);
        }
        catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException)
        {
            // A damaged history starts again empty rather than stopping the app.
        }
    }

    public ObservableCollection<Notice> Items { get; } = [];

    public int UnreadCount => Items.Count(notice => !notice.Read);

    public event PropertyChangedEventHandler? PropertyChanged;

    public Notice Add(string message, NoticeKind kind)
    {
        var notice = new Notice { Message = message, Kind = kind };
        Items.Insert(0, notice);
        while (Items.Count > Limit) Items.RemoveAt(Items.Count - 1);
        Changed();
        return notice;
    }

    public void MarkAllRead()
    {
        foreach (var notice in Items) notice.Read = true;
        Changed();
    }

    public void Remove(IEnumerable<Notice> notices)
    {
        foreach (var notice in notices.ToList()) Items.Remove(notice);
        Changed();
    }

    private void Changed([CallerMemberName] string? _ = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(UnreadCount)));
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            File.WriteAllText(_path, JsonSerializer.Serialize(Items, Json));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // History is a convenience; a full or locked disk must not stop a download.
        }
    }
}
