using System.Text.RegularExpressions;
using DownloadManager.Core.Downloads;

namespace DownloadManager.Core.LinkGrabber;

/// <summary>What a Packagizer rule's pattern is tested against.</summary>
public enum PackagizerMatch
{
    FileName,
    Address,
    Either
}

/// <summary>
/// One Packagizer rule, after JDownloader's Packagizer: links whose file name or address match the pattern get
/// the rule's folder, package name, new file name, priority and start behaviour. Empty settings leave a value alone.
/// Text settings may use the tokens {host}, {name}, {ext}, {package}, {date} and {1} to {9} for regex groups.
/// </summary>
public sealed record PackagizerRule(
    string Name,
    bool Enabled,
    string Pattern,
    PackagizerMatch MatchOn = PackagizerMatch.Either,
    string? Folder = null,
    string? PackageName = null,
    string? RenameTo = null,
    DownloadPriority? Priority = null,
    bool AutoStart = false)
{
    public Match? Test(Uri address, string fileName)
    {
        if (!Enabled || string.IsNullOrWhiteSpace(Pattern)) return null;
        try
        {
            var regex = new Regex(Pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(200));
            if (MatchOn != PackagizerMatch.Address && regex.Match(fileName) is { Success: true } byName) return byName;
            if (MatchOn != PackagizerMatch.FileName && regex.Match(address.AbsoluteUri) is { Success: true } byAddress) return byAddress;
        }
        catch (ArgumentException)
        {
        }
        catch (RegexMatchTimeoutException)
        {
        }
        return null;
    }

    /// <summary>A pattern that does not compile, explained, or null when it is valid.</summary>
    public string? PatternError
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Pattern)) return "Enter a pattern.";
            try
            {
                _ = new Regex(Pattern);
                return null;
            }
            catch (ArgumentException exception)
            {
                return exception.Message;
            }
        }
    }
}

/// <summary>The combined effect of every rule that matched one link. Text values are templates, expanded when used.</summary>
public sealed record PackagizerResult(
    IReadOnlyList<string> Rules,
    string? Folder,
    string? PackageName,
    string? RenameTo,
    DownloadPriority? Priority,
    bool AutoStart,
    IReadOnlyList<string> Groups);

public static class Packagizer
{
    /// <summary>Runs every enabled rule in order; a later matching rule overrides the values an earlier one set.</summary>
    public static PackagizerResult? Apply(IEnumerable<PackagizerRule> rules, Uri address, string fileName)
    {
        List<string>? matched = null;
        string? folder = null, package = null, rename = null;
        DownloadPriority? priority = null;
        var autoStart = false;
        IReadOnlyList<string> groups = [];
        foreach (var rule in rules)
        {
            if (rule.Test(address, fileName) is not { } match) continue;
            (matched ??= []).Add(rule.Name);
            groups = match.Groups.Cast<Group>().Skip(1).Select(group => group.Value).ToArray();
            if (!string.IsNullOrWhiteSpace(rule.Folder)) folder = rule.Folder.Trim();
            if (!string.IsNullOrWhiteSpace(rule.PackageName)) package = rule.PackageName.Trim();
            if (!string.IsNullOrWhiteSpace(rule.RenameTo)) rename = rule.RenameTo.Trim();
            if (rule.Priority is { } value) priority = value;
            autoStart |= rule.AutoStart;
        }
        return matched is null ? null : new PackagizerResult(matched, folder, package, rename, priority, autoStart, groups);
    }

    /// <summary>Fills the tokens in a template. The result never contains path separators unless the template did.</summary>
    public static string Expand(string template, Uri address, string fileName, string? packageName, IReadOnlyList<string> groups)
    {
        var extension = Path.GetExtension(fileName);
        var name = Path.GetFileNameWithoutExtension(fileName);
        var result = template
            .Replace("{host}", Clean(address.Host), StringComparison.OrdinalIgnoreCase)
            .Replace("{name}", Clean(name), StringComparison.OrdinalIgnoreCase)
            .Replace("{ext}", Clean(extension), StringComparison.OrdinalIgnoreCase)
            .Replace("{package}", Clean(packageName ?? name), StringComparison.OrdinalIgnoreCase)
            .Replace("{date}", DateTime.Now.ToString("yyyy-MM-dd"), StringComparison.OrdinalIgnoreCase);
        for (var index = 0; index < 9; index++)
            result = result.Replace("{" + (index + 1) + "}", index < groups.Count ? Clean(groups[index]) : string.Empty, StringComparison.Ordinal);
        return result.Trim();
    }

    /// <summary>A token value may not add folders or characters Windows rejects in names.</summary>
    private static string Clean(string value)
    {
        var invalid = Path.GetInvalidFileNameChars().Concat(['/', '\\', ':', '*', '?', '"', '<', '>', '|']).ToHashSet();
        return new string(value.Select(character => invalid.Contains(character) ? '_' : character).ToArray());
    }
}
