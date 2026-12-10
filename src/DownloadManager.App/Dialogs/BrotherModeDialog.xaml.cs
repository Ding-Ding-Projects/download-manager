using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using DownloadManager.App.Theme;
using DownloadManager.Core.Downloads;

namespace DownloadManager.App.Dialogs;

public partial class BrotherModeDialog : Window
{
    public BrotherModeSettings? UpdatedSettings { get; private set; }

    private readonly BrotherModeSettings _original;
    private readonly System.Collections.ObjectModel.ObservableCollection<ScheduleRow> _schedules = [];
    private readonly System.ComponentModel.ICollectionView _scheduleView;
    private SearchMatcher _search = SearchMatcher.Everything;
    private readonly System.Collections.ObjectModel.ObservableCollection<SizeRuleRow> _sizeRules = [];
    private readonly System.ComponentModel.ICollectionView _sizeRuleView;

    public BrotherModeDialog(BrotherModeSettings settings)
    {
        InitializeComponent();
        WindowFrame.Attach(this);
        _original = settings;
        foreach (var schedule in settings.EffectiveSchedules) _schedules.Add(ScheduleRow.From(schedule));
        _scheduleView = System.Windows.Data.CollectionViewSource.GetDefaultView(_schedules);
        _scheduleView.Filter = item => item is ScheduleRow row && _search.Matches(row.Name, "schedule speed window time days");
        ScheduleList.ItemsSource = _scheduleView;
        _schedules.CollectionChanged += (_, _) => UpdateScheduleEmptyState();
        UpdateScheduleEmptyState();
        foreach (var rule in settings.SizeRules) _sizeRules.Add(SizeRuleRow.From(rule));
        _sizeRuleView = System.Windows.Data.CollectionViewSource.GetDefaultView(_sizeRules);
        _sizeRuleView.Filter = item => item is SizeRuleRow row && _search.Matches(row.Name, "size file speed rule");
        SizeRuleList.ItemsSource = _sizeRuleView;
        _sizeRules.CollectionChanged += (_, _) => UpdateScheduleEmptyState();
        EnabledCheckBox.IsChecked = settings.Enabled;
        ShowDuration(ApproachMinutesBox, ApproachUnitBox, settings.Approach, Units.Length);
        ShowDuration(ShoutingMinutesBox, ShoutingUnitBox, settings.Shouting, Units.Length);
        ShowDuration(ReturnMinutesBox, ReturnUnitBox, settings.ReturnToRoom, Units.Length);
        ShowDuration(MadMinutesBox, MadUnitBox, settings.BrotherMad, Units.Length);
        SpeedLimitBox.Text = ToMib(settings.SpeedLimitBytesPerSecond);
        SmallFileBox.Text = ToMib(settings.SmallDownloadExemptionBytes);
        BurstCheckBox.IsChecked = settings.DownloadABitThenWait;
        ImmediateBytesBox.Text = ToMib(settings.ImmediateBytes);
        ResumeAtBox.Text = settings.ResumeAt.ToString("HH:mm", CultureInfo.InvariantCulture);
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
        var schedules = new List<SpeedSchedule>();
        foreach (var row in _schedules)
        {
            if (row.TryBuild(out var problem) is not { } schedule)
            {
                ValidationMessage.Text = problem ?? "Check the speed schedules.";
                return;
            }
            schedules.Add(schedule);
        }
        var sizeRules = new List<SizeSpeedRule>();
        foreach (var row in _sizeRules)
        {
            if (row.TryBuild(out var problem) is not { } rule)
            {
                ValidationMessage.Text = problem ?? "Check the size rules.";
                return;
            }
            sizeRules.Add(rule);
        }

        if (!TryMib(SpeedLimitBox.Text, out var speed) ||
            !TryMib(SmallFileBox.Text, out var smallLimit, allowZero: true) ||
            !TryMib(ImmediateBytesBox.Text, out var initialBytes) ||
            !TimeOnly.TryParse(ResumeAtBox.Text, CultureInfo.InvariantCulture, out var resumeAt))
        {
            ValidationMessage.Text = "Check the speed and size values, then enter the resume time as HH:mm.";
            return;
        }

        UpdatedSettings = _original with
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
            Schedules = schedules,
            SizeRules = sizeRules,
            SmallDownloadExemptionBytes = smallLimit
        };
        DialogResult = true;
    }

    // A month counts as 30 days and a year as 365 days.
    private static readonly (string Name, long Seconds)[] Units =
    [
        ("seconds", 1), ("minutes", 60), ("hours", 3_600), ("days", 86_400), ("months", 2_592_000), ("years", 31_536_000)
    ];

    private void AddSchedule_Click(object sender, RoutedEventArgs e)
    {
        SearchBox.Text = string.Empty;
        var row = new ScheduleRow { Name = $"Schedule {_schedules.Count + 1}" };
        _schedules.Add(row);
        Dispatcher.BeginInvoke(() =>
        {
            if (ScheduleList.ItemContainerGenerator.ContainerFromItem(row) is FrameworkElement container)
            {
                container.BringIntoView();
                Motion.Entrance(container, 0, 16);
            }
        }, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private void RemoveSchedule_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: ScheduleRow row }) _schedules.Remove(row);
    }

    private void UpdateScheduleEmptyState()
    {
        ScheduleEmptyText.Visibility = _schedules.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        SizeRuleEmptyText.Visibility = _sizeRules.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void AddSizeRule_Click(object sender, RoutedEventArgs e)
    {
        SearchBox.Text = string.Empty;
        var row = new SizeRuleRow { Name = $"Size rule {_sizeRules.Count + 1}" };
        _sizeRules.Add(row);
        Dispatcher.BeginInvoke(() =>
        {
            if (SizeRuleList.ItemContainerGenerator.ContainerFromItem(row) is FrameworkElement container)
            {
                container.BringIntoView();
                Motion.Entrance(container, 0, 16);
            }
        }, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private void RemoveSizeRule_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: SizeRuleRow row }) _sizeRules.Remove(row);
    }

    private void Search_Changed(object sender, RoutedEventArgs e)
    {
        if (SearchBox is null || SearchRegexToggle is null || _scheduleView is null || _sizeRuleView is null) return;
        _search = SearchMatcher.Create(SearchBox.Text, SearchRegexToggle.IsChecked == true);
        var sections = new (FrameworkElement Panel, string Words)[]
        {
            (EnablePanel, "enable brother mode on off grace period"),
            (TimelinePanel, "room timeline approach downstairs shouting return room mad duration seconds minutes hours days months years"),
            (SpeedPanel, "speed limits brother mode speed small downloads exemption mib"),
            (BurstPanel, "download a bit now continue later initial budget resume time"),
        };
        var shown = 0;
        foreach (var (panel, words) in sections)
        {
            var match = _search.Matches(words);
            panel.Visibility = match ? Visibility.Visible : Visibility.Collapsed;
            if (match) shown++;
        }
        _scheduleView.Refresh();
        var scheduleMatches = _schedules.Count(row => _search.Matches(row.Name, "schedule speed window time days"));
        var schedulesShown = _search.IsEmpty || scheduleMatches > 0 || _search.Matches("speed schedules add schedule");
        SchedulesPanel.Visibility = schedulesShown ? Visibility.Visible : Visibility.Collapsed;
        if (schedulesShown) shown++;

        _sizeRuleView.Refresh();
        var ruleMatches = _sizeRules.Count(row => _search.Matches(row.Name, "size file speed rule"));
        var rulesShown = _search.IsEmpty || ruleMatches > 0 || _search.Matches("speed by file size add size rule");
        SizeRulesPanel.Visibility = rulesShown ? Visibility.Visible : Visibility.Collapsed;
        if (rulesShown) shown++;

        SearchStatusText.Visibility = _search.IsEmpty ? Visibility.Collapsed : Visibility.Visible;
        SearchStatusText.Text = _search.Error ?? (shown == 0
            ? "Nothing matches. Try fewer words."
            : $"{shown} of 6 sections shown · {scheduleMatches} of {_schedules.Count} schedules and {ruleMatches} of {_sizeRules.Count} size rules match");
    }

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
