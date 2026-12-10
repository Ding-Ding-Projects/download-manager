using DownloadManager.Core.Downloads;

namespace DownloadManager.App.Settings;

public enum FileExistsPolicy
{
    Ask,
    Overwrite,
    KeepBoth,
    Skip
}

public enum FinishAction
{
    DoNothing,
    CloseApp,
    Sleep,
    Hibernate,
    ShutDown
}

public enum ScheduleRepeat
{
    Once,
    Daily,
    Weekdays,
    Weekly
}

public enum ScheduleAction
{
    StartAll,
    PauseAll,
    StopAfterCurrent,
    SetGlobalSpeedLimit,
    RemoveGlobalSpeedLimit,
    SetParallelDownloads
}

/// <summary>A scheduler entry, like JDownloader's Scheduler extension.</summary>
public sealed record ScheduleEntry
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public bool Enabled { get; init; } = true;
    public TimeOnly Time { get; init; } = new(1, 0);
    public DateOnly? Date { get; init; }
    public ScheduleRepeat Repeat { get; init; } = ScheduleRepeat.Daily;
    public DayOfWeek Day { get; init; } = DayOfWeek.Saturday;
    public ScheduleAction Action { get; init; } = ScheduleAction.StartAll;
    /// <summary>MiB/s for a speed limit, or a count for parallel downloads.</summary>
    public double Value { get; init; }

    /// <summary>The next time this entry runs after <paramref name="after"/>, or null when it never will.</summary>
    public DateTime? NextRun(DateTime after)
    {
        if (!Enabled) return null;
        if (Repeat == ScheduleRepeat.Once)
        {
            var once = (Date ?? DateOnly.FromDateTime(after)).ToDateTime(Time);
            return once > after ? once : null;
        }
        for (var day = 0; day < 8; day++)
        {
            var date = after.Date.AddDays(day);
            var candidate = date + Time.ToTimeSpan();
            if (candidate <= after) continue;
            var matches = Repeat switch
            {
                ScheduleRepeat.Weekdays => date.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday),
                ScheduleRepeat.Weekly => date.DayOfWeek == Day,
                _ => true
            };
            if (matches) return candidate;
        }
        return null;
    }

    public string Describe() => Action switch
    {
        ScheduleAction.StartAll => "Start all downloads",
        ScheduleAction.PauseAll => "Pause all downloads",
        ScheduleAction.StopAfterCurrent => "Stop after current downloads",
        ScheduleAction.SetGlobalSpeedLimit => $"Limit speed to {Value:0.##} MiB/s",
        ScheduleAction.RemoveGlobalSpeedLimit => "Remove the speed limit",
        ScheduleAction.SetParallelDownloads => $"Run {Math.Clamp((int)Value, 1, 20)} downloads at the same time",
        _ => Action.ToString()
    };
}
