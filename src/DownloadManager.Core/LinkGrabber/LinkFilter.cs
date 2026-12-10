using System.Text.RegularExpressions;

namespace DownloadManager.Core.LinkGrabber;

public enum FilterAction
{
    DoNotAdd,
    AddUnchecked
}

public enum SizeCondition
{
    Any,
    Under,
    Over
}

/// <summary>A LinkGrabber filter rule, like JDownloader's LinkFilter: links that match are skipped or added unchecked.</summary>
public sealed record LinkFilterRule
{
    public string Name { get; init; } = "New filter";
    public bool Enabled { get; init; } = true;
    /// <summary>A case-insensitive regular expression tested against the file name and the address. Empty matches everything.</summary>
    public string Pattern { get; init; } = string.Empty;
    public SizeCondition Size { get; init; } = SizeCondition.Any;
    public long SizeBytes { get; init; }
    public FilterAction Action { get; init; } = FilterAction.DoNotAdd;

    public static IReadOnlyList<LinkFilterRule> Presets { get; } =
    [
        new() { Name = "Skip .sfv and .nfo files", Pattern = @"\.(sfv|nfo)$" },
        new() { Name = "Skip sample videos", Pattern = @"(^|[._ -])sample([._ -]|$)" },
        new() { Name = "Skip files under 1 MB", Size = SizeCondition.Under, SizeBytes = 1024 * 1024, Action = FilterAction.AddUnchecked }
    ];

    /// <summary>
    /// Whether the rule matches. A size condition only applies once the size is known, so it is checked
    /// again after the link check.
    /// </summary>
    public bool Matches(string fileName, Uri address, long? size)
    {
        if (!Enabled) return false;
        if (!string.IsNullOrWhiteSpace(Pattern))
        {
            try
            {
                var regex = new Regex(Pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
                if (!regex.IsMatch(fileName) && !regex.IsMatch(address.AbsoluteUri)) return false;
            }
            catch (Exception exception) when (exception is ArgumentException or RegexMatchTimeoutException)
            {
                return false;
            }
        }
        return Size switch
        {
            SizeCondition.Under => size is { } under && under < SizeBytes,
            SizeCondition.Over => size is { } over && over > SizeBytes,
            _ => true
        };
    }
}
