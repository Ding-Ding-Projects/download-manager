using System.Globalization;
using System.Reflection;

namespace DownloadManager.App.Shell;

/// <summary>
/// The running build's version, source commit and that commit's time, read from metadata the release workflow
/// stamped into this assembly. Nothing here comes from the clock, a file date or a hand-written label; a local
/// build without the metadata reports that the information is unavailable.
/// </summary>
public static class Provenance
{
    private static readonly Assembly Self = typeof(Provenance).Assembly;

    private static string? Metadata(string key) =>
        Self.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(attribute => attribute.Key == key)?.Value is { Length: > 0 } value ? value : null;

    public static string? Commit => Metadata("SourceCommit");

    public static DateTimeOffset? UpdatedAt =>
        DateTimeOffset.TryParse(Metadata("SourceCommitTime"), CultureInfo.InvariantCulture, DateTimeStyles.None, out var time) ? time : null;

    /// <summary>The release version; null for a local build, whose assembly keeps the default 1.0.0.</summary>
    public static string? Version => Commit is null ? null : Self.GetName().Version?.ToString();

    /// <summary>"Version 1.0.57.1 · updated 2026-12-10 17:05:12 Eastern Standard Time (UTC−05:00)".</summary>
    public static string FrontLine
    {
        get
        {
            if (Version is not { } version || UpdatedAt is not { } updated) return "Version information unavailable in this build";
            var local = updated.ToLocalTime();
            var zone = TimeZoneInfo.Local;
            var name = zone.IsDaylightSavingTime(local) ? zone.DaylightName : zone.StandardName;
            var offset = local.Offset;
            var sign = offset < TimeSpan.Zero ? "−" : "+";
            return $"Version {version} · updated {local:yyyy-MM-dd HH:mm:ss} {name} (UTC{sign}{offset.Duration():hh\\:mm})";
        }
    }
}
