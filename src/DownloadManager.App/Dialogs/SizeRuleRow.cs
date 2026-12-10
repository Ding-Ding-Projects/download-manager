using System.ComponentModel;
using System.Globalization;
using DownloadManager.Core.Downloads;

namespace DownloadManager.App.Dialogs;

/// <summary>An editable file-size speed rule in the Brother Mode dialog.</summary>
public sealed class SizeRuleRow : INotifyPropertyChanged
{
    private static readonly (string Name, long Bytes)[] SizeUnits =
        [("KB", 1L << 10), ("MB", 1L << 20), ("GB", 1L << 30), ("TB", 1L << 40)];
    private string _name = "New size rule";
    private bool _noUpperBound;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Name
    {
        get => _name;
        set { _name = value; Raise(nameof(Name)); }
    }

    public bool Enabled { get; set; } = true;
    public string MinimumText { get; set; } = "0";
    public int MinimumUnitIndex { get; set; } = 1;
    public string MaximumText { get; set; } = "500";
    public int MaximumUnitIndex { get; set; } = 1;
    public string SpeedText { get; set; } = "1";

    public bool NoUpperBound
    {
        get => _noUpperBound;
        set { _noUpperBound = value; Raise(nameof(NoUpperBound)); Raise(nameof(HasUpperBound)); }
    }

    public bool HasUpperBound => !_noUpperBound;
    public string[] Units { get; } = SizeUnits.Select(unit => unit.Name).ToArray();

    public static SizeRuleRow From(SizeSpeedRule rule)
    {
        var row = new SizeRuleRow
        {
            Name = rule.Name,
            Enabled = rule.Enabled,
            SpeedText = (rule.SpeedLimitBytesPerSecond / 1024d / 1024d).ToString("0.##", CultureInfo.InvariantCulture),
            NoUpperBound = rule.MaximumBytes is null
        };
        (row.MinimumText, row.MinimumUnitIndex) = Show(rule.MinimumBytes);
        if (rule.MaximumBytes is { } maximum) (row.MaximumText, row.MaximumUnitIndex) = Show(maximum);
        return row;
    }

    private static (string Text, int Unit) Show(long bytes)
    {
        for (var index = SizeUnits.Length - 1; index >= 0; index--)
            if (bytes >= SizeUnits[index].Bytes && bytes % SizeUnits[index].Bytes == 0)
                return ((bytes / SizeUnits[index].Bytes).ToString(CultureInfo.InvariantCulture), index);
        return ((bytes / (double)SizeUnits[0].Bytes).ToString("0.##", CultureInfo.InvariantCulture), 0);
    }

    private static bool TryBytes(string text, int unit, out long bytes)
    {
        bytes = 0;
        if (unit < 0 || unit >= SizeUnits.Length ||
            !double.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount) ||
            amount < 0 || amount * SizeUnits[unit].Bytes > long.MaxValue / 2)
            return false;
        bytes = (long)Math.Round(amount * SizeUnits[unit].Bytes, MidpointRounding.AwayFromZero);
        return true;
    }

    /// <summary>Builds the stored rule, or returns a message that says what to fix.</summary>
    public SizeSpeedRule? TryBuild(out string? problem)
    {
        problem = null;
        var label = string.IsNullOrWhiteSpace(Name) ? "A size rule" : $"“{Name.Trim()}”";
        if (!TryBytes(MinimumText, MinimumUnitIndex, out var minimum))
        {
            problem = $"{label} needs a starting size of 0 or more.";
            return null;
        }
        long? maximum = null;
        if (!NoUpperBound)
        {
            if (!TryBytes(MaximumText, MaximumUnitIndex, out var upper) || upper < minimum)
            {
                problem = $"{label} needs an ending size at least as large as its starting size, or choose “and up”.";
                return null;
            }
            maximum = upper;
        }
        if (!double.TryParse(SpeedText, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var mib) ||
            mib < 0.01 || mib > 1_048_576)
        {
            problem = $"{label} needs a speed of at least 0.01 MiB/s.";
            return null;
        }
        return new SizeSpeedRule(
            string.IsNullOrWhiteSpace(Name) ? "Size rule" : Name.Trim(),
            Enabled,
            minimum,
            maximum,
            (long)Math.Round(mib * 1024 * 1024, MidpointRounding.AwayFromZero));
    }

    private void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
