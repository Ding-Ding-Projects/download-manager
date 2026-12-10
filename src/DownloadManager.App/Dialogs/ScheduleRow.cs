using System.ComponentModel;
using System.Globalization;
using DownloadManager.Core.Downloads;

namespace DownloadManager.App.Dialogs;

/// <summary>An editable speed schedule in the Brother Mode dialog.</summary>
public sealed class ScheduleRow : INotifyPropertyChanged
{
    private static readonly (string Name, long Seconds)[] LengthUnits = [("seconds", 1), ("minutes", 60), ("hours", 3_600)];
    private string _name = "New schedule";

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Name
    {
        get => _name;
        set
        {
            _name = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name)));
        }
    }

    public bool Enabled { get; set; } = true;
    public string StartText { get; set; } = "18:00";
    public string LengthText { get; set; } = "2";
    public int UnitIndex { get; set; } = 2;
    public string SpeedText { get; set; } = "1";
    public bool Monday { get; set; }
    public bool Tuesday { get; set; }
    public bool Wednesday { get; set; }
    public bool Thursday { get; set; }
    public bool Friday { get; set; }
    public bool Saturday { get; set; }
    public bool Sunday { get; set; }

    public string[] Units { get; } = LengthUnits.Select(unit => unit.Name).ToArray();

    public static ScheduleRow From(SpeedSchedule schedule)
    {
        var row = new ScheduleRow
        {
            Name = schedule.Name,
            Enabled = schedule.Enabled,
            StartText = schedule.Start.ToString("HH:mm", CultureInfo.InvariantCulture),
            SpeedText = (schedule.SpeedLimitBytesPerSecond / 1024d / 1024d).ToString("0.##", CultureInfo.InvariantCulture)
        };
        var seconds = Math.Max(0, schedule.DurationSeconds);
        row.UnitIndex = 0;
        for (var index = LengthUnits.Length - 1; index >= 0; index--)
            if (seconds > 0 && seconds % LengthUnits[index].Seconds == 0) { row.UnitIndex = index; break; }
        row.LengthText = (seconds / LengthUnits[row.UnitIndex].Seconds).ToString(CultureInfo.InvariantCulture);
        foreach (var day in schedule.Days) row.SetDay(day, true);
        return row;
    }

    /// <summary>Builds the stored schedule, or returns a message that says what to fix.</summary>
    public SpeedSchedule? TryBuild(out string? problem)
    {
        problem = null;
        var label = string.IsNullOrWhiteSpace(Name) ? "A schedule" : $"“{Name.Trim()}”";
        if (!TimeOnly.TryParse(StartText, CultureInfo.InvariantCulture, out var start))
        {
            problem = $"{label} needs a start time as HH:mm.";
            return null;
        }
        if (UnitIndex < 0 || UnitIndex >= LengthUnits.Length ||
            !long.TryParse(LengthText.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var amount) ||
            amount < 1 || amount * LengthUnits[UnitIndex].Seconds > SpeedSchedule.MaximumDurationSeconds)
        {
            problem = $"{label} needs a length from 1 second to 24 hours.";
            return null;
        }
        if (!double.TryParse(SpeedText, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var mib) ||
            mib < 0.01 || mib > 1_048_576)
        {
            problem = $"{label} needs a speed of at least 0.01 MiB/s.";
            return null;
        }
        return new SpeedSchedule(
            string.IsNullOrWhiteSpace(Name) ? "Schedule" : Name.Trim(),
            Enabled,
            start,
            amount * LengthUnits[UnitIndex].Seconds,
            (long)Math.Round(mib * 1024 * 1024, MidpointRounding.AwayFromZero),
            Days().ToArray());
    }

    private IEnumerable<DayOfWeek> Days()
    {
        if (Monday) yield return DayOfWeek.Monday;
        if (Tuesday) yield return DayOfWeek.Tuesday;
        if (Wednesday) yield return DayOfWeek.Wednesday;
        if (Thursday) yield return DayOfWeek.Thursday;
        if (Friday) yield return DayOfWeek.Friday;
        if (Saturday) yield return DayOfWeek.Saturday;
        if (Sunday) yield return DayOfWeek.Sunday;
    }

    private void SetDay(DayOfWeek day, bool value)
    {
        switch (day)
        {
            case DayOfWeek.Monday: Monday = value; break;
            case DayOfWeek.Tuesday: Tuesday = value; break;
            case DayOfWeek.Wednesday: Wednesday = value; break;
            case DayOfWeek.Thursday: Thursday = value; break;
            case DayOfWeek.Friday: Friday = value; break;
            case DayOfWeek.Saturday: Saturday = value; break;
            case DayOfWeek.Sunday: Sunday = value; break;
        }
    }
}
