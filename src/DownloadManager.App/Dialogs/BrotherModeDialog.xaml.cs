using System.Globalization;
using System.Windows;
using DownloadManager.Core.Downloads;

namespace DownloadManager.App.Dialogs;

public partial class BrotherModeDialog : Window
{
    public BrotherModeSettings? UpdatedSettings { get; private set; }

    public BrotherModeDialog(BrotherModeSettings settings)
    {
        InitializeComponent();
        EnabledCheckBox.IsChecked = settings.Enabled;
        ApproachMinutesBox.Text = settings.ApproachMinutes.ToString(CultureInfo.InvariantCulture);
        ShoutingMinutesBox.Text = settings.ShoutingMinutes.ToString(CultureInfo.InvariantCulture);
        ReturnMinutesBox.Text = settings.ReturnToRoomMinutes.ToString(CultureInfo.InvariantCulture);
        MadMinutesBox.Text = settings.BrotherMadMinutes.ToString(CultureInfo.InvariantCulture);
        SpeedLimitBox.Text = ToMib(settings.SpeedLimitBytesPerSecond);
        ScheduledSpeedBox.Text = ToMib(settings.ScheduledSpeedLimitBytesPerSecond);
        SmallFileBox.Text = ToMib(settings.SmallDownloadExemptionBytes);
        BurstCheckBox.IsChecked = settings.DownloadABitThenWait;
        ImmediateBytesBox.Text = ToMib(settings.ImmediateBytes);
        ResumeAtBox.Text = settings.ResumeAt.ToString("HH:mm", CultureInfo.InvariantCulture);
        ScheduledStartBox.Text = settings.ScheduledStart.ToString("HH:mm", CultureInfo.InvariantCulture);
        ScheduledDurationBox.Text = settings.ScheduledDurationMinutes.ToString(CultureInfo.InvariantCulture);
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        ValidationMessage.Text = string.Empty;
        if (!TryMinutes(ApproachMinutesBox.Text, out var approach) ||
            !TryMinutes(ShoutingMinutesBox.Text, out var shouting) ||
            !TryMinutes(ReturnMinutesBox.Text, out var returning) ||
            !TryMinutes(MadMinutesBox.Text, out var mad) ||
            !TryMinutes(ScheduledDurationBox.Text, out var scheduledDuration, allowZero: false))
        {
            ValidationMessage.Text = "Enter whole minutes from 0 to 1,440. The scheduled window must be at least 1 minute.";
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
            ApproachMinutes = approach,
            ShoutingMinutes = shouting,
            ReturnToRoomMinutes = returning,
            BrotherMadMinutes = mad,
            SpeedLimitBytesPerSecond = speed,
            DownloadABitThenWait = BurstCheckBox.IsChecked == true,
            ImmediateBytes = initialBytes,
            ResumeAt = resumeAt,
            ScheduledSpeedLimitBytesPerSecond = scheduledSpeed,
            ScheduledStart = scheduledStart,
            ScheduledDurationMinutes = scheduledDuration,
            SmallDownloadExemptionBytes = smallLimit
        };
        DialogResult = true;
    }

    private static bool TryMinutes(string text, out int value, bool allowZero = true) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) &&
        value >= (allowZero ? 0 : 1) && value <= 1440;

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
