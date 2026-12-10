using System.Diagnostics;
using System.Text.RegularExpressions;

namespace DownloadManager.Core.Events;

/// <summary>When an event action runs.</summary>
public enum EventTrigger
{
    DownloadFinished,
    DownloadFailed,
    PackageFinished,
    ExtractionFinished,
    AllFinished
}

/// <summary>What an event action does.</summary>
public enum EventActionKind
{
    RunProgram,
    ShowNotification,
    OpenFolder
}

/// <summary>
/// One event action, a small subset of JDownloader's Event Scripter: when the trigger fires for a download whose
/// file name or address matches the optional pattern, run a program, show a notification or open the folder.
/// Text may use {file}, {path}, {folder}, {package}, {url}, {host}, {size} and {error}.
/// </summary>
public sealed record EventActionRule(
    string Name,
    bool Enabled,
    EventTrigger Trigger,
    EventActionKind Action,
    string? Pattern = null,
    string? Program = null,
    string? Arguments = null,
    string? Message = null)
{
    public bool Matches(EventContext context)
    {
        if (!Enabled || context.Trigger != Trigger) return false;
        if (string.IsNullOrWhiteSpace(Pattern)) return true;
        try
        {
            return Regex.IsMatch(context.FileName, Pattern, RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(200)) ||
                   Regex.IsMatch(context.Url, Pattern, RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(200));
        }
        catch (Exception exception) when (exception is ArgumentException or RegexMatchTimeoutException)
        {
            return false;
        }
    }

    public string? Problem => Action switch
    {
        EventActionKind.RunProgram when string.IsNullOrWhiteSpace(Program) => $"“{Name}” needs a program to run.",
        EventActionKind.ShowNotification when string.IsNullOrWhiteSpace(Message) => $"“{Name}” needs a message.",
        _ => PatternProblem
    };

    private string? PatternProblem
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Pattern)) return null;
            try { _ = new Regex(Pattern); return null; }
            catch (ArgumentException exception) { return $"“{Name}” has a pattern that is not valid: {exception.Message}"; }
        }
    }
}

/// <summary>The facts an event action can use.</summary>
public sealed record EventContext(EventTrigger Trigger, string FileName, string Path, string Folder, string Package, string Url, string Host, long? Size, string? Error)
{
    public static string Describe(EventTrigger trigger) => trigger switch
    {
        EventTrigger.DownloadFinished => "A download finishes",
        EventTrigger.DownloadFailed => "A download fails",
        EventTrigger.PackageFinished => "Every file of a package finishes",
        EventTrigger.ExtractionFinished => "An archive is extracted",
        _ => "All downloads finish"
    };

    /// <summary>Fills the tokens. Values used as program arguments are quoted so spaces in paths stay together.</summary>
    public string Expand(string template, bool quote)
    {
        string Value(string value) => quote ? "\"" + value.Replace("\"", "\\\"") + "\"" : value;
        return template
            .Replace("{file}", Value(FileName), StringComparison.OrdinalIgnoreCase)
            .Replace("{path}", Value(Path), StringComparison.OrdinalIgnoreCase)
            .Replace("{folder}", Value(Folder), StringComparison.OrdinalIgnoreCase)
            .Replace("{package}", Value(Package), StringComparison.OrdinalIgnoreCase)
            .Replace("{url}", Value(Url), StringComparison.OrdinalIgnoreCase)
            .Replace("{host}", Value(Host), StringComparison.OrdinalIgnoreCase)
            .Replace("{size}", (Size ?? 0).ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase)
            .Replace("{error}", Value(Error ?? string.Empty), StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>Runs the matching actions for an event. Programs start without waiting; failures are reported, never thrown.</summary>
public static class EventActionRunner
{
    public static IReadOnlyList<string> Run(IEnumerable<EventActionRule> rules, EventContext context, Action<string> notify)
    {
        var problems = new List<string>();
        foreach (var rule in rules.Where(rule => rule.Problem is null && rule.Matches(context)))
        {
            try
            {
                switch (rule.Action)
                {
                    case EventActionKind.RunProgram:
                        Process.Start(new ProcessStartInfo(context.Expand(rule.Program!, quote: false), context.Expand(rule.Arguments ?? string.Empty, quote: true))
                        {
                            UseShellExecute = false,
                            WorkingDirectory = Directory.Exists(context.Folder) ? context.Folder : string.Empty
                        })?.Dispose();
                        break;
                    case EventActionKind.ShowNotification:
                        notify(context.Expand(rule.Message!, quote: false));
                        break;
                    case EventActionKind.OpenFolder when Directory.Exists(context.Folder):
                        Process.Start(new ProcessStartInfo("explorer.exe", "\"" + context.Folder + "\"") { UseShellExecute = true })?.Dispose();
                        break;
                }
            }
            catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException or FileNotFoundException)
            {
                problems.Add($"Event action “{rule.Name}” could not run: {exception.Message}");
            }
        }
        return problems;
    }
}
