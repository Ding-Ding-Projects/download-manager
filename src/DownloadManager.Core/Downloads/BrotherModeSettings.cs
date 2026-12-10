using System.Text.Json.Serialization;

namespace DownloadManager.Core.Downloads;

public sealed record BrotherModeSettings
{
    public bool Enabled { get; init; }
    public int ApproachMinutes { get; init; } = 6;
    public int ShoutingMinutes { get; init; } = 3;
    public int ReturnToRoomMinutes { get; init; } = 4;
    public int BrotherMadMinutes { get; init; } = 60;
    public long SpeedLimitBytesPerSecond { get; init; } = 512 * 1024;
    public bool DownloadABitThenWait { get; init; }
    public long ImmediateBytes { get; init; } = 256 * 1024 * 1024;
    public TimeOnly ResumeAt { get; init; } = new(22, 0);
    public long ScheduledSpeedLimitBytesPerSecond { get; init; } = 2 * 1024 * 1024;
    public TimeOnly ScheduledStart { get; init; } = new(23, 0);
    public int ScheduledDurationMinutes { get; init; } = 120;
    public long SmallDownloadExemptionBytes { get; init; } = 25 * 1024 * 1024;

    // Second-precision durations. When a value is absent, the older whole-minute setting applies,
    // so settings saved by earlier versions keep their meaning.
    public long? ApproachSeconds { get; init; }
    public long? ShoutingSeconds { get; init; }
    public long? ReturnToRoomSeconds { get; init; }
    public long? BrotherMadSeconds { get; init; }
    public long? ScheduledDurationSeconds { get; init; }

    /// <summary>
    /// Named daily speed schedules. They always apply, whether Brother Mode is on or off. When the list is empty the single legacy window above is used,
    /// so settings saved by earlier versions keep working.
    /// </summary>
    public IReadOnlyList<SpeedSchedule> Schedules { get; init; } = [];

    /// <summary>Speed limits for files whose size falls in a range. They always apply, whether Brother Mode is on or off.</summary>
    public IReadOnlyList<SizeSpeedRule> SizeRules { get; init; } = [];

    /// <summary>The schedules that apply: the saved list, or one schedule built from the legacy window.</summary>
    [JsonIgnore]
    public IReadOnlyList<SpeedSchedule> EffectiveSchedules => Schedules.Count > 0
        ? Schedules
        : [new SpeedSchedule("Scheduled window", true, ScheduledStart, (long)ScheduledDuration.TotalSeconds, ScheduledSpeedLimitBytesPerSecond, [])];

    /// <summary>The longest duration any Brother Mode period may use: one hundred 365-day years.</summary>
    public const long MaximumDurationSeconds = 100L * 365 * 24 * 60 * 60;

    [JsonIgnore]
    public TimeSpan Approach => Duration(ApproachSeconds, ApproachMinutes);
    [JsonIgnore]
    public TimeSpan Shouting => Duration(ShoutingSeconds, ShoutingMinutes);
    [JsonIgnore]
    public TimeSpan ReturnToRoom => Duration(ReturnToRoomSeconds, ReturnToRoomMinutes);
    [JsonIgnore]
    public TimeSpan BrotherMad => Duration(BrotherMadSeconds, BrotherMadMinutes);
    [JsonIgnore]
    public TimeSpan ScheduledDuration => Duration(ScheduledDurationSeconds, ScheduledDurationMinutes);

    private static TimeSpan Duration(long? seconds, int minutes) =>
        TimeSpan.FromSeconds(Math.Clamp(seconds ?? minutes * 60L, 0, MaximumDurationSeconds));

    /// <summary>
    /// The speed limit for a file right now, or null for none. Size rules and saved speed schedules always apply,
    /// whether Brother Mode is on or off. Brother Mode adds its own limit between the end of the grace period and
    /// the moment the brother gives up. When several limits apply, the slowest wins.
    /// </summary>
    public long? GetSpeedLimit(DateTimeOffset now, DateTimeOffset modeStartedAt, long? totalBytes, long receivedBytes)
    {
        if (totalBytes is null) return null;
        long? limit = null;
        void Take(long value)
        {
            if (value > 0 && (limit is null || value < limit)) limit = value;
        }

        foreach (var rule in SizeRules)
            if (rule.Covers(totalBytes.Value)) Take(rule.SpeedLimitBytesPerSecond);

        if (totalBytes.Value > SmallDownloadExemptionBytes)
        {
            // Saved schedules run on their own clock. The single legacy window only stands in for them while Brother Mode is on.
            foreach (var schedule in Enabled ? EffectiveSchedules : Schedules)
                if (schedule.IsActive(now)) Take(schedule.SpeedLimitBytesPerSecond);

            if (Enabled)
            {
                var elapsed = now - modeStartedAt;
                var grace = Approach + Shouting + ReturnToRoom;
                if (elapsed >= grace && elapsed < BrotherMad) Take(SpeedLimitBytesPerSecond);
            }
        }
        return limit is { } slowest ? Math.Max(1, slowest) : null;
    }

    public DateTimeOffset? GetDeferredResume(DateTimeOffset now, long receivedBytes)
    {
        if (!Enabled || !DownloadABitThenWait || receivedBytes < ImmediateBytes) return null;
        var localNow = TimeOnly.FromDateTime(now.LocalDateTime);
        if (localNow >= ResumeAt) return null;
        return new DateTimeOffset(now.Year, now.Month, now.Day, ResumeAt.Hour, ResumeAt.Minute, 0, now.Offset);
    }
}

/// <summary>A named daily window with its own speed limit. An empty day list means every day.</summary>
public sealed record SpeedSchedule(
    string Name,
    bool Enabled,
    TimeOnly Start,
    long DurationSeconds,
    long SpeedLimitBytesPerSecond,
    IReadOnlyList<DayOfWeek> Days)
{
    public const long MaximumDurationSeconds = 24 * 60 * 60;

    public bool IsActive(DateTimeOffset now)
    {
        if (!Enabled || DurationSeconds <= 0) return false;
        var length = TimeSpan.FromSeconds(Math.Min(DurationSeconds, MaximumDurationSeconds));
        var todayStart = now.Date + Start.ToTimeSpan();
        var windowStart = now < todayStart ? todayStart.AddDays(-1) : todayStart;
        if (now < windowStart || now >= windowStart.Add(length)) return false;
        return Days is not { Count: > 0 } || Days.Contains(windowStart.DayOfWeek);
    }
}

/// <summary>
/// A speed limit for files from <see cref="MinimumBytes"/> up to <see cref="MaximumBytes"/> inclusive.
/// A missing maximum means there is no upper bound.
/// </summary>
public sealed record SizeSpeedRule(
    string Name,
    bool Enabled,
    long MinimumBytes,
    long? MaximumBytes,
    long SpeedLimitBytesPerSecond)
{
    public bool Covers(long totalBytes) =>
        Enabled && SpeedLimitBytesPerSecond > 0 && totalBytes >= MinimumBytes &&
        (MaximumBytes is null || totalBytes <= MaximumBytes.Value);
}
