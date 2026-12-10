using System.ComponentModel;
using System.Globalization;
using DownloadManager.Core.LinkGrabber;

namespace DownloadManager.App.Grabber;

/// <summary>An editable LinkGrabber filter rule in Settings.</summary>
public sealed class FilterRuleRow : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public string Name { get; set; } = "New filter";
    public bool Enabled { get; set; } = true;
    public string Pattern { get; set; } = string.Empty;
    public int ActionIndex { get; set; }
    public int SizeIndex { get; set; }
    public string SizeText { get; set; } = "1";
    private bool _visible = true;
    public bool Visible { get => _visible; set { _visible = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Visible))); } }

    public string[] Actions { get; } = ["Do not add", "Add unchecked"];
    public string[] SizeConditions { get; } = ["Any size", "Under (MB)", "Over (MB)"];

    public static FilterRuleRow From(LinkFilterRule rule) => new()
    {
        Name = rule.Name,
        Enabled = rule.Enabled,
        Pattern = rule.Pattern,
        ActionIndex = (int)rule.Action,
        SizeIndex = (int)rule.Size,
        SizeText = (rule.SizeBytes / 1048576d).ToString("0.##", CultureInfo.InvariantCulture)
    };

    public LinkFilterRule? TryBuild(out string? problem)
    {
        problem = null;
        if (!string.IsNullOrWhiteSpace(Pattern))
        {
            try { _ = new System.Text.RegularExpressions.Regex(Pattern); }
            catch (ArgumentException exception)
            {
                problem = $"The filter “{Name}” has a pattern that is not valid: {exception.Message}";
                return null;
            }
        }
        long sizeBytes = 0;
        if (SizeIndex > 0)
        {
            if (!double.TryParse(SizeText, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var mb) || mb < 0)
            {
                problem = $"The filter “{Name}” needs a size in MB.";
                return null;
            }
            sizeBytes = (long)Math.Round(mb * 1048576);
        }
        if (string.IsNullOrWhiteSpace(Pattern) && SizeIndex == 0)
        {
            problem = $"The filter “{Name}” needs a pattern or a size, or it would match every link.";
            return null;
        }
        return new LinkFilterRule
        {
            Name = string.IsNullOrWhiteSpace(Name) ? "Filter" : Name.Trim(),
            Enabled = Enabled,
            Pattern = Pattern.Trim(),
            Action = (FilterAction)Math.Clamp(ActionIndex, 0, 1),
            Size = (SizeCondition)Math.Clamp(SizeIndex, 0, 2),
            SizeBytes = sizeBytes
        };
    }
}
