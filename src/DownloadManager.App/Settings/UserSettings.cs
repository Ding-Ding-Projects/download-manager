using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using DownloadManager.Core.Downloads;
using DownloadManager.Core.Extraction;
using DownloadManager.Core.LinkGrabber;
using DownloadManager.Core.Machines;

namespace DownloadManager.App.Settings;

/// <summary>When finished downloads leave the list (their files stay on disk).</summary>
public enum FinishedCleanup
{
    Keep,
    Immediately,
    AtStartup
}

/// <summary>
/// Interface accommodations for attention, each switched on separately and all off by default.
/// </summary>
public sealed record AttentionModes
{
    /// <summary>Dims everything except the selected download and the queue.</summary>
    public bool Focus { get; init; }
    /// <summary>No motion and no pop-up messages except warnings and problems.</summary>
    public bool LowStimulation { get; init; }
    /// <summary>Shows how long the app has been open and how long since anything changed.</summary>
    public bool TimeAwareness { get; init; }
    /// <summary>Shows one next action that the user chose.</summary>
    public bool OneThing { get; init; }
    public string? NextAction { get; init; }
    /// <summary>A quiet reminder when waiting downloads have not moved for a while.</summary>
    public bool Momentum { get; init; }
    public int MomentumMinutes { get; init; } = 20;
    public DateTimeOffset? MomentumSnoozedUntil { get; init; }
}

public sealed record UserSettings
{
    public string DownloadRoot { get; init; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "Download Manager");
    public Dictionary<DownloadCategory, string> CategoryFolders { get; init; } = [];
    public BrotherModeSettings BrotherMode { get; init; } = new();
    public bool MotionEnabled { get; init; } = true;
    public AttentionModes Attention { get; init; } = new();
    public string AccentHex { get; init; } = "#2DD4BF";
    public bool StartWithWindows { get; init; } = true;
    public bool StartMinimized { get; init; } = true;
    public bool CloseToTray { get; init; } = true;
    public IReadOnlyList<DownloadMachine> Machines { get; init; } = [];
    public DownloadLimits Limits { get; init; } = new();
    public ExtractionSettings Extraction { get; init; } = new();
    public IReadOnlyList<LinkFilterRule> LinkFilters { get; init; } = [];
    /// <summary>Packagizer rules, applied in order to every link the LinkGrabber collects.</summary>
    public IReadOnlyList<PackagizerRule> PackagizerRules { get; init; } = [];
    /// <summary>Host accounts; each secret is encrypted for the current Windows user.</summary>
    public IReadOnlyList<DownloadManager.App.Accounts.SavedAccount> Accounts { get; init; } = [];
    public DownloadManager.Core.Reconnect.ReconnectSettings Reconnect { get; init; } = new();
    /// <summary>Proxy mode and servers; each proxy password is encrypted for the current Windows user.</summary>
    public DownloadManager.Core.Network.ProxySettings Proxy { get; init; } = new();
    public bool FolderWatchEnabled { get; init; } = true;
    /// <summary>Shows the queue grouped by the package each file was grabbed in.</summary>
    public bool GroupByPackage { get; init; } = true;
    /// <summary>Listens on 127.0.0.1:9666 for Click'n'Load links from websites, like JDownloader.</summary>
    public bool ClickNLoadEnabled { get; init; } = true;
    /// <summary>Programs, notifications or folders to open when downloads finish, fail or are extracted.</summary>
    public IReadOnlyList<DownloadManager.Core.Events.EventActionRule> EventActions { get; init; } = [];
    public FinishedCleanup FinishedCleanup { get; init; } = FinishedCleanup.Keep;
    /// <summary>The app version that last started, to celebrate a fresh install or an update once.</summary>
    public string? LastRunVersion { get; init; }
    /// <summary>Set once the first-run setup is finished or skipped to the end.</summary>
    public bool SetupCompleted { get; init; }
    /// <summary>The setup step to come back to when the setup was closed part way through.</summary>
    public int SetupResumeStep { get; init; }
    /// <summary>Set once the guided tour has been offered after setup.</summary>
    public bool TourOffered { get; init; }
    public FileExistsPolicy FileExists { get; init; } = FileExistsPolicy.Ask;
    public IReadOnlyList<ScheduleEntry> Schedule { get; init; } = [];
    public string? FolderWatchPath { get; init; }

    public string EffectiveFolderWatchPath => string.IsNullOrWhiteSpace(FolderWatchPath)
        ? Path.Combine(DownloadRoot, "folderwatch")
        : FolderWatchPath;

    public string FolderFor(DownloadCategory category) => CategoryFolders.TryGetValue(category, out var folder)
        ? folder
        : DownloadClassifier.GetDefaultFolder(category, DownloadRoot);
}

public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions Options = CreateOptions();
    private readonly string _settingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DownloadManager", "settings.json");

    public UserSettings Current { get; private set; } = new();

    public UserSettings Load()
    {
        try
        {
            if (File.Exists(_settingsPath))
                Current = JsonSerializer.Deserialize<UserSettings>(File.ReadAllText(_settingsPath), Options) ?? new UserSettings();
        }
        catch
        {
            Current = new UserSettings();
        }
        return Current;
    }

    public void Save(UserSettings settings)
    {
        SettingsHistory.Instance.Record(Current, settings, Options);
        Directory.CreateDirectory(Path.GetDirectoryName(_settingsPath)!);
        var temporary = _settingsPath + ".new";
        File.WriteAllText(temporary, JsonSerializer.Serialize(settings, Options));
        File.Move(temporary, _settingsPath, overwrite: true);
        Current = settings;
    }

    /// <summary>A copy of the current settings with one top-level setting replaced by its saved JSON value.</summary>
    public UserSettings WithSetting(string name, string json)
    {
        var node = System.Text.Json.Nodes.JsonNode.Parse(JsonSerializer.Serialize(Current, Options))!.AsObject();
        node[name] = System.Text.Json.Nodes.JsonNode.Parse(json);
        return node.Deserialize<UserSettings>(Options) ?? Current;
    }

    /// <summary>The settings as JSON for export, without accounts and proxies, which hold encrypted secrets.</summary>
    public string Export()
    {
        var node = System.Text.Json.Nodes.JsonNode.Parse(JsonSerializer.Serialize(Current, Options))!.AsObject();
        foreach (var name in SettingsHistory.Private) node.Remove(name);
        node["exportedBy"] = "Download Manager";
        node["exportedAt"] = DateTimeOffset.Now.ToString("o");
        return node.ToJsonString(Options);
    }

    /// <summary>
    /// Reads exported settings. Accounts, proxies and the first-run markers of this PC are kept; everything else is taken
    /// from the file. Returns the new settings and the names of the settings that would change.
    /// </summary>
    public (UserSettings Settings, IReadOnlyList<string> Changed) PrepareImport(string json)
    {
        var incoming = System.Text.Json.Nodes.JsonNode.Parse(json) as System.Text.Json.Nodes.JsonObject
            ?? throw new JsonException("The file is not a settings export.");
        var current = System.Text.Json.Nodes.JsonNode.Parse(JsonSerializer.Serialize(Current, Options))!.AsObject();
        var changed = new List<string>();
        foreach (var (name, value) in incoming.ToList())
        {
            if (!current.ContainsKey(name) || SettingsHistory.Private.Contains(name) || SettingsHistory.Ignored.Contains(name)) continue;
            if (System.Text.Json.Nodes.JsonNode.DeepEquals(current[name], value)) continue;
            current[name] = value?.DeepClone();
            changed.Add(name);
        }
        var settings = current.Deserialize<UserSettings>(Options) ?? throw new JsonException("The settings could not be read.");
        return (settings, changed);
    }

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions { WriteIndented = true };
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }
}
