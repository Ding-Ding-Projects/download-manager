using System.ComponentModel;
using System.Globalization;

namespace DownloadManager.App.Settings;

/// <summary>An editable scheduler entry in Settings.</summary>
public sealed class SchedulerRow : INotifyPropertyChanged
{
    private string _next = string.Empty;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public bool Enabled { get; set; } = true;
    public string TimeText { get; set; } = "01:00";
    public int RepeatIndex { get; set; } = 1;
    public int DayIndex { get; set; } = 6;
    public int ActionIndex { get; set; }
    public string ValueText { get; set; } = "2";
    public string Next { get => _next; set { _next = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Next))); } }

    public string[] Repeats { get; } = ["Once", "Daily", "Weekdays", "Weekly"];
    public string[] Days { get; } = ["Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"];
    public string[] Actions { get; } =
        ["Start all", "Pause all", "Stop after current", "Set global speed limit (MiB/s)", "Remove speed limit", "Set downloads at the same time"];

    public static SchedulerRow From(ScheduleEntry entry) => new()
    {
        Id = entry.Id,
        Enabled = entry.Enabled,
        TimeText = entry.Time.ToString("HH:mm", CultureInfo.InvariantCulture),
        RepeatIndex = (int)entry.Repeat,
        DayIndex = (int)entry.Day,
        ActionIndex = (int)entry.Action,
        ValueText = entry.Value.ToString("0.##", CultureInfo.InvariantCulture)
    };

    public ScheduleEntry? TryBuild(out string? problem)
    {
        problem = null;
        if (!TimeOnly.TryParseExact(TimeText.Trim(), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
        {
            problem = $"“{TimeText}” is not a time. Use 24-hour HH:mm.";
            return null;
        }
        var action = (ScheduleAction)Math.Clamp(ActionIndex, 0, Actions.Length - 1);
        double value = 0;
        if (action is ScheduleAction.SetGlobalSpeedLimit or ScheduleAction.SetParallelDownloads &&
            (!double.TryParse(ValueText, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value) || value <= 0 ||
             (action == ScheduleAction.SetParallelDownloads && value > 20)))
        {
            problem = action == ScheduleAction.SetParallelDownloads ? "Downloads at the same time must be 1 to 20." : "Enter a speed above 0 MiB/s.";
            return null;
        }
        var repeat = (ScheduleRepeat)Math.Clamp(RepeatIndex, 0, 3);
        var date = repeat == ScheduleRepeat.Once
            ? DateOnly.FromDateTime(DateTime.Now.TimeOfDay < time.ToTimeSpan() ? DateTime.Today : DateTime.Today.AddDays(1))
            : (DateOnly?)null;
        return new ScheduleEntry
        {
            Id = Id,
            Enabled = Enabled,
            Time = time,
            Date = date,
            Repeat = repeat,
            Day = (DayOfWeek)Math.Clamp(DayIndex, 0, 6),
            Action = action,
            Value = value
        };
    }
}
