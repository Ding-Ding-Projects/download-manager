using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace DownloadManager.App.Settings;

public sealed record SettingsChange(Guid Id, DateTimeOffset Time, string Setting, string? Before, string? After, bool Restorable)
{
    [System.Text.Json.Serialization.JsonIgnore] public string Title => SettingsHistory.Describe(Setting);
    [System.Text.Json.Serialization.JsonIgnore] public string TimeText => Time.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
    [System.Text.Json.Serialization.JsonIgnore] public string BeforeText => Before is null ? "(not set)" : SettingsHistory.Short(Before);
    [System.Text.Json.Serialization.JsonIgnore] public string AfterText => After is null ? "(not set)" : SettingsHistory.Short(After);
}

/// <summary>
/// Keeps every settings change on this PC, newest first, so any earlier value can be seen and restored.
/// Accounts and proxies are recorded as changed without their values, because they hold encrypted secrets.
/// </summary>
public sealed class SettingsHistory
{
    private const int Limit = 1_000;
    public static readonly HashSet<string> Private = ["Accounts", "Proxy"];
    public static readonly HashSet<string> Ignored = ["LastRunVersion", "SetupResumeStep", "SetupCompleted", "TourOffered"];
    private readonly string _path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DownloadManager", "settings-history.json");

    public static SettingsHistory Instance { get; } = new();

    private SettingsHistory()
    {
        try
        {
            if (File.Exists(_path) && JsonSerializer.Deserialize<List<SettingsChange>>(File.ReadAllText(_path)) is { } saved)
                foreach (var change in saved.Take(Limit)) Items.Add(change);
        }
        catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException)
        {
        }
    }

    public ObservableCollection<SettingsChange> Items { get; } = [];

    public event EventHandler? Changed;

    public void Record(UserSettings before, UserSettings after, JsonSerializerOptions options)
    {
        if (ReferenceEquals(before, after)) return;
        var old = JsonNode.Parse(JsonSerializer.Serialize(before, options))!.AsObject();
        var now = JsonNode.Parse(JsonSerializer.Serialize(after, options))!.AsObject();
        var time = DateTimeOffset.Now;
        var added = 0;
        foreach (var name in old.Select(pair => pair.Key).Union(now.Select(pair => pair.Key)))
        {
            if (Ignored.Contains(name)) continue;
            var a = old[name];
            var b = now[name];
            if (JsonNode.DeepEquals(a, b)) continue;
            var secret = Private.Contains(name);
            Items.Insert(0, new SettingsChange(Guid.NewGuid(), time, name,
                secret ? null : a?.ToJsonString(), secret ? null : b?.ToJsonString(), !secret && a is not null));
            added++;
        }
        if (added == 0) return;
        while (Items.Count > Limit) Items.RemoveAt(Items.Count - 1);
        Write();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Remove(IEnumerable<SettingsChange> changes)
    {
        foreach (var change in changes.ToList()) Items.Remove(change);
        Write();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Write()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            File.WriteAllText(_path, JsonSerializer.Serialize(Items));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    /// <summary>"MaxParallelDownloads" becomes "Max parallel downloads".</summary>
    public static string Describe(string name)
    {
        var words = Regex.Replace(name, "(?<=[a-z0-9])(?=[A-Z])", " ").ToLowerInvariant();
        return Private.Contains(name) ? char.ToUpperInvariant(words[0]) + words[1..] + " (values not shown)" : char.ToUpperInvariant(words[0]) + words[1..];
    }

    public static string Short(string json) => json.Length > 160 ? json[..160] + "…" : json;
}
