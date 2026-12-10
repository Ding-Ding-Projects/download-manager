using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using DownloadManager.App.Theme;
using DownloadManager.Core.Downloads;

namespace DownloadManager.App.Dialogs;

public partial class BrotherModeDialog : Window
{
    public BrotherModeSettings? UpdatedSettings { get; private set; }

    public BrotherModeDialog(BrotherModeSettings settings)
    {
        InitializeComponent();
        WindowFrame.Attach(this);
        EnabledCheckBox.IsChecked = settings.Enabled;
        ShowDuration(ApproachMinutesBox, ApproachUnitBox, settings.Approach, Units.Length);
        ShowDuration(ShoutingMinutesBox, ShoutingUnitBox, settings.Shouting, Units.Length);
        ShowDuration(ReturnMinutesBox, ReturnUnitBox, settings.ReturnToRoom, Units.Length);
        ShowDuration(MadMinutesBox, MadUnitBox, settings.BrotherMad, Units.Length);
        SpeedLimitBox.Text = ToMib(settings.SpeedLimitBytesPerSecond);
        ScheduledSpeedBox.Text = ToMib(settings.ScheduledSpeedLimitBytesPerSecond);
        SmallFileBox.Text = ToMib(settings.SmallDownloadExemptionBytes);
        BurstCheckBox.IsChecked = settings.DownloadABitThenWait;
        ImmediateBytesBox.Text = ToMib(settings.ImmediateBytes);
        ResumeAtBox.Text = settings.ResumeAt.ToString("HH:mm", CultureInfo.InvariantCulture);
        ScheduledStartBox.Text = settings.ScheduledStart.ToString("HH:mm", CultureInfo.InvariantCulture);
        ShowDuration(ScheduledDurationBox, ScheduledDurationUnitBox, settings.ScheduledDuration, WindowUnitCount);
        foreach (var box in new[] { ApproachMinutesBox, ShoutingMinutesBox, ReturnMinutesBox, MadMinutesBox })
            box.TextChanged += (_, _) => UpdateTimeline();
        foreach (var unit in new[] { ApproachUnitBox, ShoutingUnitBox, ReturnUnitBox, MadUnitBox })
            unit.SelectionChanged += (_, _) => UpdateTimeline();
        Loaded += (_, _) =>
        {
            UpdateTimeline();
            Motion.Cascade(SegApproach, SegShouting, SegReturn, SegLimited);
        };
    }

    private void UpdateTimeline()
    {
        long Read(TextBox box, ComboBox unit) => TryDuration(box, unit, out var value) ? value : 0;
        var approach = Read(ApproachMinutesBox, ApproachUnitBox);
        var shouting = Read(ShoutingMinutesBox, ShoutingUnitBox);
        var returning = Read(ReturnMinutesBox, ReturnUnitBox);
        var limited = Math.Max(0, Read(MadMinutesBox, MadUnitBox) - approach - shouting - returning);
        var parts = new[] { approach, shouting, returning, limited };
        var total = Math.Max(1, parts.Sum());
        for (var index = 0; index < parts.Length; index++)
            TimelineGrid.ColumnDefinitions[index].Width = new GridLength(Math.Max(parts[index], total * 0.04), GridUnitType.Star);
        TimelineCaption.Text = limited > 0
            ? $"The speed limit starts after {Describe(approach + shouting + returning)} and lasts {Describe(limited)}."
            : "The mad period ends before the speed limit would begin, so no limit applies.";
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        ValidationMessage.Text = string.Empty;
        try { Save(); }
        finally
        {
            if (!string.IsNullOrEmpty(ValidationMessage.Text)) Motion.Shake(FormScroll);
        }
    }

    private void Save()
    {
        if (!TryDuration(ApproachMinutesBox, ApproachUnitBox, out var approach) ||
            !TryDuration(ShoutingMinutesBox, ShoutingUnitBox, out var shouting) ||
            !TryDuration(ReturnMinutesBox, ReturnUnitBox, out var returning) ||
            !TryDuration(MadMinutesBox, MadUnitBox, out var mad))
        {
            ValidationMessage.Text = "Enter whole numbers for each period. Each period can be up to 100 years.";
            return;
        }
        if (!TryDuration(ScheduledDurationBox, ScheduledDurationUnitBox, out var scheduledDuration, 24 * 60 * 60) || scheduledDuration < 1)
        {
            ValidationMessage.Text = "The scheduled window must be at least 1 second and at most 24 hours.";
            return;
        }

        if (!TryMib(SpeedLimitBox.Text, out var speed) ||
            !TryMib(ScheduledSpeedBox.Text, out var scheduledSpeed) ||
            !TryMib(SmallFileBox.Text, out var smallLimit, allowZero: true) ||
            !TryMib(ImmediateBytesBox.Text, out var initialBytes) ||
            !TimeOnly.TryParse(ResumeAtBox.Text, CultureInfo.InvariantCulture, out var resumeAt) ||
            !TimeOnly.TryParse(ScheduledStartBox.Text, CultureInfo.InvariantCulture, out var scheduledStart))
        {
            ValidationMessage.Text = "Check the speed and size values, then enter both times as HH:mm.";
            return;
        }

        UpdatedSettings = new BrotherModeSettings
        {
            Enabled = EnabledCheckBox.IsChecked == true,
            ApproachSeconds = approach,
            ShoutingSeconds = shouting,
            ReturnToRoomSeconds = returning,
            BrotherMadSeconds = mad,
            SpeedLimitBytesPerSecond = speed,
            DownloadABitThenWait = BurstCheckBox.IsChecked == true,
            ImmediateBytes = initialBytes,
            ResumeAt = resumeAt,
            ScheduledSpeedLimitBytesPerSecond = scheduledSpeed,
            ScheduledStart = scheduledStart,
            ScheduledDurationSeconds = scheduledDuration,
            SmallDownloadExemptionBytes = smallLimit
        };
        DialogResult = true;
    }

    // A month counts as 30 days and a year as 365 days.
    private static readonly (string Name, long Seconds)[] Units =
    [
        ("seconds", 1), ("minutes", 60), ("hours", 3_600), ("days", 86_400), ("months", 2_592_000), ("years", 31_536_000)
    ];
    private const int WindowUnitCount = 3;

    private static void ShowDuration(TextBox box, ComboBox unit, TimeSpan value, int unitCount)
    {
        unit.ItemsSource = Units.Take(unitCount).Select(item => item.Name).ToArray();
        var seconds = (long)value.TotalSeconds;
        var chosen = 1;
        if (seconds > 0)
            for (var index = unitCount - 1; index >= 0; index--)
                if (seconds % Units[index].Seconds == 0) { chosen = index; break; }
        box.Text = (seconds / Units[chosen].Seconds).ToString(CultureInfo.InvariantCulture);
        unit.SelectedIndex = chosen;
    }

    private static bool TryDuration(TextBox box, ComboBox unit, out long seconds, long maximum = BrotherModeSettings.MaximumDurationSeconds)
    {
        seconds = 0;
        if (unit.SelectedIndex < 0 || !long.TryParse(box.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var amount))
            return false;
        try { seconds = checked(amount * Units[unit.SelectedIndex].Seconds); }
        catch (OverflowException) { return false; }
        return seconds <= maximum;
    }

    private static string Describe(long seconds)
    {
        if (seconds <= 0) return "no time";
        var parts = new List<string>();
        var rest = seconds;
        for (var index = Units.Length - 1; index >= 0 && parts.Count < 2; index--)
        {
            var count = rest / Units[index].Seconds;
            if (count == 0) continue;
            rest -= count * Units[index].Seconds;
            var name = Units[index].Name;
            parts.Add($"{count:N0} {(count == 1 ? name.TrimEnd('s') : name)}");
        }
        return string.Join(" ", parts);
    }

    private static bool TryMib(string text, out long bytes, bool allowZero = false)
    {
        bytes = 0;
        if (!double.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var mib)) return false;
        if (mib < (allowZero ? 0 : 0.01) || mib > 1_048_576) return false;
        bytes = checked((long)Math.Round(mib * 1024 * 1024, MidpointRounding.AwayFromZero));
        return true;
    }

    private static string ToMib(long bytes) => (bytes / 1024d / 1024d).ToString("0.##", CultureInfo.InvariantCulture);
}
