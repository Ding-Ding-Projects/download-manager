using System.Text.RegularExpressions;

namespace DownloadManager.App.Theme;

/// <summary>
/// Shared text matching for every search field: plain text ignores case; regular expressions are
/// case-insensitive and stop after 200 ms so a slow pattern cannot freeze the window.
/// </summary>
public sealed class SearchMatcher
{
    private readonly Regex? _pattern;
    private readonly string _text;

    private SearchMatcher(string text, Regex? pattern, string? error)
    {
        _text = text;
        _pattern = pattern;
        Error = error;
    }

    public static SearchMatcher Everything { get; } = new(string.Empty, null, null);

    /// <summary>Set when the regular expression is not valid; the matcher then matches nothing.</summary>
    public string? Error { get; }

    public bool IsEmpty => _text.Length == 0;

    public static SearchMatcher Create(string? query, bool regularExpression)
    {
        var text = (query ?? string.Empty).Trim();
        if (text.Length == 0) return Everything;
        if (!regularExpression) return new SearchMatcher(text, null, null);
        try
        {
            return new SearchMatcher(text, new Regex(text, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
                TimeSpan.FromMilliseconds(200)), null);
        }
        catch (ArgumentException exception)
        {
            return new SearchMatcher(text, null, $"That pattern is not valid: {exception.Message}");
        }
    }

    public bool Matches(params string?[] values)
    {
        if (IsEmpty) return true;
        if (Error is not null) return false;
        foreach (var value in values)
        {
            if (string.IsNullOrEmpty(value)) continue;
            try
            {
                if (_pattern?.IsMatch(value) ?? value.Contains(_text, StringComparison.OrdinalIgnoreCase)) return true;
            }
            catch (RegexMatchTimeoutException)
            {
                return false;
            }
        }
        return false;
    }
}
