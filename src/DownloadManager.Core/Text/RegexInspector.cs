using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace DownloadManager.Core.Text;

/// <summary>One piece of a pattern and what it means.</summary>
public sealed record RegexToken(int Index, string Text, string Meaning);

/// <summary>One match, with each group's value.</summary>
public sealed record RegexMatchInfo(int Index, int Length, string Value, IReadOnlyList<(string Name, bool Success, int Index, string Value)> Groups);

/// <summary>The result of running a pattern over sample text.</summary>
public sealed record RegexTestResult(
    string? Error,
    IReadOnlyList<RegexMatchInfo> Matches,
    bool TimedOut,
    bool Truncated,
    TimeSpan Elapsed,
    string? Replaced);

/// <summary>
/// Explains, checks and tests .NET regular expressions for the regex builder. Everything runs locally, with a time limit
/// on every match and a cap on sample size, so a pattern with runaway backtracking cannot freeze the app.
/// </summary>
public static class RegexInspector
{
    public const int MaxSampleLength = 100_000;
    public const int MaxMatches = 1_000;
    public static readonly TimeSpan MatchTimeout = TimeSpan.FromMilliseconds(250);

    /// <summary>The engine every search in the app uses.</summary>
    public static string EngineName => $".NET System.Text.RegularExpressions (backtracking engine), runtime {Environment.Version}";

    /// <summary>Inline options the builder writes at the start of a pattern, and what each does.</summary>
    public static IReadOnlyList<(char Letter, string Name, string Meaning)> InlineOptions { get; } =
    [
        ('i', "Ignore case", "Letters match in either case. Searches in this app ignore case unless the pattern starts with (?-i)."),
        ('m', "Multiline", "^ and $ match at the start and end of every line, not only the whole text."),
        ('s', "Single line", ". also matches a line break."),
        ('x', "Ignore spaces", "Spaces in the pattern are ignored and # starts a comment."),
        ('n', "Explicit capture", "Only named groups capture; plain (…) groups do not.")
    ];

    private static readonly Regex LeadingOptions = new(@"^\(\?([imsxn]*)(?:-([imsxn]+))?\)", RegexOptions.CultureInvariant);

    /// <summary>Reads the options set and cleared by an inline group at the start of the pattern.</summary>
    public static (HashSet<char> On, HashSet<char> Off, string Body) SplitOptions(string pattern)
    {
        var match = LeadingOptions.Match(pattern);
        if (!match.Success || match.Length == 2) return (new HashSet<char>(), new HashSet<char>(), pattern);
        return (new HashSet<char>(match.Groups[1].Value), new HashSet<char>(match.Groups[2].Value), pattern[match.Length..]);
    }

    /// <summary>Writes the options back as one inline group at the start of the pattern; none leaves the body alone.</summary>
    public static string JoinOptions(IEnumerable<char> on, IEnumerable<char> off, string body)
    {
        var set = new string(on.Distinct().OrderBy(c => c).ToArray());
        var cleared = new string(off.Distinct().Where(c => !set.Contains(c)).OrderBy(c => c).ToArray());
        if (set.Length == 0 && cleared.Length == 0) return body;
        return "(?" + set + (cleared.Length > 0 ? "-" + cleared : string.Empty) + ")" + body;
    }

    public static string? Validate(string pattern)
    {
        try
        {
            _ = new Regex(pattern, RegexOptions.CultureInvariant, MatchTimeout);
            return null;
        }
        catch (ArgumentException exception)
        {
            return exception.Message;
        }
    }

    /// <summary>Plain-language warnings about patterns likely to backtrack for a very long time on some input.</summary>
    public static IReadOnlyList<string> Risks(string pattern)
    {
        var risks = new List<string>();
        if (Regex.IsMatch(pattern, @"\((?:[^()\\]|\\.)*[+*](?:[^()\\]|\\.)*\)[+*{]", RegexOptions.None, MatchTimeout))
            risks.Add("A repeated group contains its own repeat, such as (a+)+. Some text that almost matches can take a very long time; make the inner part atomic with (?>…) or remove one repeat.");
        if (Regex.IsMatch(pattern, @"\.\*.*\.\*.*\.\*", RegexOptions.None, MatchTimeout))
            risks.Add("Three or more .* in one pattern can try many ways to split the text. Use more specific classes such as [^/]* where you can.");
        if (Regex.IsMatch(pattern, @"\(([^()|]+)\|\1\)[+*]", RegexOptions.None, MatchTimeout))
            risks.Add("Both sides of the alternation can match the same text inside a repeat, which multiplies the ways to match.");
        return risks;
    }

    /// <summary>Splits a pattern into tokens with a short explanation of each.</summary>
    public static IReadOnlyList<RegexToken> Explain(string pattern)
    {
        var tokens = new List<RegexToken>();
        var i = 0;
        while (i < pattern.Length)
        {
            var start = i;
            var c = pattern[i];
            string text;
            string meaning;
            if (c == '\\' && i + 1 < pattern.Length)
            {
                var next = pattern[i + 1];
                if ((next is 'p' or 'P') && i + 2 < pattern.Length && pattern[i + 2] == '{')
                {
                    var end = pattern.IndexOf('}', i);
                    end = end < 0 ? pattern.Length - 1 : end;
                    text = pattern[i..(end + 1)];
                    meaning = (next == 'p' ? "A character in the Unicode category or block " : "A character not in the Unicode category or block ") + text[3..^1];
                    i = end + 1;
                }
                else if (next == 'u' && i + 5 < pattern.Length)
                {
                    text = pattern.Substring(i, 6);
                    meaning = int.TryParse(text[2..], System.Globalization.NumberStyles.HexNumber, null, out var code)
                        ? $"The character U+{code:X4} ({(char.IsControl((char)code) ? "control" : ((char)code).ToString())})"
                        : "A \\u escape that needs four hexadecimal digits";
                    i += 6;
                }
                else if (next == 'k' && i + 2 < pattern.Length && pattern[i + 2] == '<')
                {
                    var end = pattern.IndexOf('>', i);
                    end = end < 0 ? pattern.Length - 1 : end;
                    text = pattern[i..(end + 1)];
                    meaning = $"The same text the group named {text[3..^1]} matched";
                    i = end + 1;
                }
                else
                {
                    text = pattern.Substring(i, 2);
                    meaning = next switch
                    {
                        'd' => "A digit",
                        'D' => "Any character except a digit",
                        'w' => "A word character (letter, digit or underscore)",
                        'W' => "Any character except a word character",
                        's' => "A space, tab or line break",
                        'S' => "Any character except white space",
                        'b' => "A word boundary (takes no characters)",
                        'B' => "Not a word boundary (takes no characters)",
                        'A' => "The very start of the text",
                        'z' => "The very end of the text",
                        'Z' => "The end of the text, or before a final line break",
                        'G' => "Where the previous match ended",
                        't' => "A tab",
                        'n' => "A line feed",
                        'r' => "A carriage return",
                        >= '1' and <= '9' => $"The same text group {next} matched",
                        _ => $"The character {next} itself"
                    };
                    i += 2;
                }
            }
            else if (c == '[')
            {
                var end = i + 1;
                if (end < pattern.Length && pattern[end] == '^') end++;
                if (end < pattern.Length && pattern[end] == ']') end++;
                while (end < pattern.Length && pattern[end] != ']') end += pattern[end] == '\\' ? 2 : 1;
                end = Math.Min(end, pattern.Length - 1);
                text = pattern[i..(end + 1)];
                meaning = text.StartsWith("[^", StringComparison.Ordinal) ? $"One character not in {text}" : $"One character from {text}";
                if (text.Contains("-[", StringComparison.Ordinal)) meaning += " (with a subtracted class)";
                i = end + 1;
            }
            else if (c == '(')
            {
                (text, meaning) = Group(pattern, i);
                i += text.Length;
            }
            else if (c is '*' or '+' or '?' || (c == '{' && Regex.IsMatch(pattern[i..], @"^\{\d+(,\d*)?\}")))
            {
                var end = i;
                if (c == '{')
                {
                    var close = pattern.IndexOf('}', i);
                    end = close < 0 ? i : close;
                }
                var lazy = end + 1 < pattern.Length && pattern[end + 1] == '?';
                text = pattern[i..(end + 1 + (lazy ? 1 : 0))];
                var amount = c switch
                {
                    '*' => "zero or more times",
                    '+' => "one or more times",
                    '?' => "optionally",
                    _ => Braces(text.TrimEnd('?'))
                };
                meaning = $"Repeat the previous item {amount}" + (lazy ? ", as few times as possible" : ", as many times as possible");
                i += text.Length;
            }
            else
            {
                text = c.ToString();
                meaning = c switch
                {
                    '.' => "Any character except a line break",
                    '^' => "The start of the text (or of a line in multiline mode)",
                    '$' => "The end of the text (or of a line in multiline mode)",
                    '|' => "Or: the part before or the part after",
                    ')' => "End of group",
                    ' ' => "A space",
                    _ => $"The character {c}"
                };
                i++;
            }
            tokens.Add(new RegexToken(start, text, meaning));
        }
        return tokens;
    }

    private static string Braces(string text)
    {
        var inner = text.Trim('{', '}');
        var parts = inner.Split(',');
        return parts.Length switch
        {
            1 => $"exactly {parts[0]} times",
            _ when parts[1].Length == 0 => $"at least {parts[0]} times",
            _ => $"{parts[0]} to {parts[1]} times"
        };
    }

    private static (string Text, string Meaning) Group(string pattern, int i)
    {
        string Opening(int length) => pattern.Substring(i, Math.Min(length, pattern.Length - i));
        if (!pattern[i..].StartsWith("(?", StringComparison.Ordinal)) return ("(", "Start of a numbered capture group");
        var rest = pattern[(i + 2)..];
        if (rest.StartsWith(':')) return (Opening(3), "Start of a group that does not capture");
        if (rest.StartsWith('>')) return (Opening(3), "Start of an atomic group: once it matches, it never gives characters back");
        if (rest.StartsWith('=')) return (Opening(3), "Start of a lookahead: the text ahead must match, without taking it");
        if (rest.StartsWith('!')) return (Opening(3), "Start of a negative lookahead: the text ahead must not match");
        if (rest.StartsWith("<=", StringComparison.Ordinal)) return (Opening(4), "Start of a lookbehind: the text before must match");
        if (rest.StartsWith("<!", StringComparison.Ordinal)) return (Opening(4), "Start of a negative lookbehind: the text before must not match");
        if (rest.StartsWith('#'))
        {
            var close = pattern.IndexOf(')', i);
            return (pattern[i..(close < 0 ? pattern.Length : close + 1)], "A comment, ignored when matching");
        }
        if (rest.StartsWith('<') || rest.StartsWith('\''))
        {
            var closeChar = rest[0] == '<' ? '>' : '\'';
            var close = pattern.IndexOf(closeChar, i + 3);
            if (close > 0) return (pattern[i..(close + 1)], $"Start of a capture group named {pattern[(i + 3)..close]}");
        }
        if (rest.StartsWith('('))
        {
            var close = pattern.IndexOf(')', i + 3);
            if (close > 0) return (pattern[i..(close + 1)], $"A condition: the next part depends on whether {pattern[(i + 3)..close]} matched");
        }
        var options = Regex.Match(pattern[i..], @"^\(\?[imsxn]*(?:-[imsxn]+)?[:)]");
        if (options.Success)
            return (options.Value, options.Value.EndsWith(':') ? "Start of a group with its own options" : "Turns options on or off from here on");
        return ("(?", "A group construct this explainer does not describe; the engine still runs it");
    }

    /// <summary>Runs the pattern over the sample within the time limit; replacement is applied when given.</summary>
    public static RegexTestResult Test(string pattern, string sample, string? replacement)
    {
        var truncated = sample.Length > MaxSampleLength;
        if (truncated) sample = sample[..MaxSampleLength];
        Regex regex;
        try
        {
            regex = new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, MatchTimeout);
        }
        catch (ArgumentException exception)
        {
            return new RegexTestResult(exception.Message, [], false, truncated, TimeSpan.Zero, null);
        }
        var matches = new List<RegexMatchInfo>();
        var watch = Stopwatch.StartNew();
        string? replaced = null;
        try
        {
            for (var match = regex.Match(sample); match.Success && matches.Count < MaxMatches; match = match.NextMatch())
            {
                var groups = new List<(string, bool, int, string)>();
                foreach (var name in regex.GetGroupNames().Skip(1))
                {
                    var group = match.Groups[name];
                    groups.Add((name, group.Success, group.Index, group.Value));
                }
                matches.Add(new RegexMatchInfo(match.Index, match.Length, match.Value, groups));
            }
            if (replacement is not null) replaced = regex.Replace(sample, replacement);
        }
        catch (RegexMatchTimeoutException)
        {
            watch.Stop();
            return new RegexTestResult(null, matches, true, truncated, watch.Elapsed, null);
        }
        watch.Stop();
        return new RegexTestResult(null, matches, false, truncated, watch.Elapsed, replaced);
    }

    /// <summary>The pattern as a C# verbatim string literal.</summary>
    public static string AsCSharp(string pattern) => "@\"" + pattern.Replace("\"", "\"\"") + "\"";

    /// <summary>The pattern as a JavaScript regular expression literal (the flavors differ; see the builder notes).</summary>
    public static string AsJavaScript(string pattern)
    {
        var (on, _, body) = SplitOptions(pattern);
        var flags = new StringBuilder("i");
        if (on.Contains('m')) flags.Append('m');
        if (on.Contains('s')) flags.Append('s');
        return "/" + body.Replace("/", "\\/") + "/" + flags + "u";
    }
}
