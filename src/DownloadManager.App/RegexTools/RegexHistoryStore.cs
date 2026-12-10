using System.IO;
using System.Text.Json;

namespace DownloadManager.App.RegexTools;

public sealed record RegexHistoryEntry(string Pattern, bool Saved)
{
    public string Kind => Saved ? "Saved" : "Recent";
}

/// <summary>
/// Saved and recent patterns, kept separately for each search field and stored only on this PC.
/// Sample text is never stored.
/// </summary>
public sealed class RegexHistoryStore
{
    private const int RecentLimit = 20;
    private readonly string _path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DownloadManager", "regex-builder.json");
    private Dictionary<string, FieldHistory> _fields = [];

    public static RegexHistoryStore Instance { get; } = new();

    private sealed class FieldHistory
    {
        public List<string> Saved { get; set; } = [];
        public List<string> Recent { get; set; } = [];
    }

    private RegexHistoryStore()
    {
        try
        {
            if (File.Exists(_path)) _fields = JsonSerializer.Deserialize<Dictionary<string, FieldHistory>>(File.ReadAllText(_path)) ?? [];
        }
        catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException)
        {
            _fields = [];
        }
    }

    private FieldHistory Field(string key)
    {
        if (!_fields.TryGetValue(key, out var field)) _fields[key] = field = new FieldHistory();
        return field;
    }

    public IReadOnlyList<RegexHistoryEntry> For(string key)
    {
        var field = Field(key);
        return field.Saved.Select(pattern => new RegexHistoryEntry(pattern, true))
            .Concat(field.Recent.Where(pattern => !field.Saved.Contains(pattern)).Select(pattern => new RegexHistoryEntry(pattern, false)))
            .ToList();
    }

    public void Save(string key, string pattern)
    {
        var field = Field(key);
        if (!field.Saved.Contains(pattern)) field.Saved.Insert(0, pattern);
        Write();
    }

    public void Forget(string key, string pattern)
    {
        Field(key).Saved.Remove(pattern);
        Write();
    }

    public void Remember(string key, string pattern)
    {
        if (string.IsNullOrWhiteSpace(pattern)) return;
        var field = Field(key);
        field.Recent.Remove(pattern);
        field.Recent.Insert(0, pattern);
        if (field.Recent.Count > RecentLimit) field.Recent.RemoveRange(RecentLimit, field.Recent.Count - RecentLimit);
        Write();
    }

    private void Write()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            File.WriteAllText(_path, JsonSerializer.Serialize(_fields));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}
