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

    public long? GetSpeedLimit(DateTimeOffset now, DateTimeOffset modeStartedAt, long? totalBytes, long receivedBytes)
    {
        if (!Enabled || totalBytes is null || totalBytes <= SmallDownloadExemptionBytes) return null;

        var elapsed = now - modeStartedAt;
        var grace = TimeSpan.FromMinutes(Math.Max(0, ApproachMinutes + ShoutingMinutes + ReturnToRoomMinutes));
        if (elapsed < grace || elapsed >= TimeSpan.FromMinutes(Math.Max(0, BrotherMadMinutes))) return null;

        var scheduledStart = now.Date + ScheduledStart.ToTimeSpan();
        var windowStart = now < scheduledStart ? scheduledStart.AddDays(-1) : scheduledStart;
        if (now >= windowStart && now < windowStart.AddMinutes(Math.Max(0, ScheduledDurationMinutes)))
            return Math.Max(1, ScheduledSpeedLimitBytesPerSecond);

        return Math.Max(1, SpeedLimitBytesPerSecond);
    }

    public DateTimeOffset? GetDeferredResume(DateTimeOffset now, long receivedBytes)
    {
        if (!Enabled || !DownloadABitThenWait || receivedBytes < ImmediateBytes) return null;
        var localNow = TimeOnly.FromDateTime(now.LocalDateTime);
        if (localNow >= ResumeAt) return null;
        return new DateTimeOffset(now.Year, now.Month, now.Day, ResumeAt.Hour, ResumeAt.Minute, 0, now.Offset);
    }
}
