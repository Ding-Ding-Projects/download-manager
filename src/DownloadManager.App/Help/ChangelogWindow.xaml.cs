using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DownloadManager.App.Theme;
using Microsoft.Win32;

namespace DownloadManager.App.Help;

public sealed record ChangeEntry(string Sha, string Subject, string Category, DateTimeOffset Date, string Url)
{
    public string ShortSha => Sha.Length >= 7 ? Sha[..7] : Sha;
}

public sealed record VersionEntry(string Version, DateTimeOffset Date, IReadOnlyList<ChangeEntry> Changes)
{
    public string Title => Version == "unreleased" ? "Not released yet" : $"Version {Version}";
    public string DateText => Date.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.CurrentCulture);
}

/// <summary>
/// Shows every released version with its changes and commit IDs, read from the changelog the release workflow
/// generated from git history. Filters by search (plain or regex) and a date range, and exports what is shown.
/// </summary>
public partial class ChangelogWindow : Window
{
    private readonly IReadOnlyList<VersionEntry> _all;
    private IReadOnlyList<VersionEntry> _shown = [];

    public ChangelogWindow()
    {
        InitializeComponent();
        WindowFrame.Attach(this);
        _all = Load(out var problem);
        if (problem is not null)
        {
            EmptyText.Text = problem;
            EmptyText.Visibility = Visibility.Visible;
        }
        Apply();
    }

    private static IReadOnlyList<VersionEntry> Load(out string? problem)
    {
        problem = null;
        var path = Path.Combine(AppContext.BaseDirectory, "changelog.json");
        if (!File.Exists(path))
        {
            problem = "This build has no changelog. Release builds include one generated from the project's history.";
            return [];
        }
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var repository = document.RootElement.GetProperty("repository").GetString() ?? "Ding-Ding-Projects/download-manager";
            return document.RootElement.GetProperty("versions").EnumerateArray().Select(version => new VersionEntry(
                version.GetProperty("version").GetString() ?? "?",
                DateTimeOffset.Parse(version.GetProperty("date").GetString()!, CultureInfo.InvariantCulture),
                version.GetProperty("changes").EnumerateArray().Select(change =>
                {
                    var sha = change.GetProperty("sha").GetString() ?? string.Empty;
                    return new ChangeEntry(sha, change.GetProperty("subject").GetString() ?? string.Empty, change.GetProperty("category").GetString() ?? "Changed",
                        DateTimeOffset.Parse(change.GetProperty("date").GetString()!, CultureInfo.InvariantCulture), $"https://github.com/{repository}/commit/{sha}");
                }).ToList())).ToList();
        }
        catch (Exception exception) when (exception is IOException or JsonException or FormatException or KeyNotFoundException or InvalidOperationException)
        {
            problem = "The changelog could not be read: " + exception.Message;
            return [];
        }
    }

    private void Apply()
    {
        var search = SearchMatcher.Create(SearchBox.Text, RegexToggle.IsChecked == true);
        var from = FromPicker.SelectedDate;
        var to = ToPicker.SelectedDate;
        if (from is { } start && to is { } end && start > end)
        {
            FilterError.Text = "The From date is after the To date, so nothing can match. Change one of them.";
            FilterError.Visibility = Visibility.Visible;
        }
        else if (search.Error is { } error)
        {
            FilterError.Text = error;
            FilterError.Visibility = Visibility.Visible;
        }
        else FilterError.Visibility = Visibility.Collapsed;

        _shown = _all.Select(version => version with
        {
            Changes = version.Changes.Where(change =>
                (from is null || change.Date.LocalDateTime.Date >= from.Value.Date) &&
                (to is null || change.Date.LocalDateTime.Date <= to.Value.Date) &&
                search.Matches(version.Version, change.Subject, change.Category, change.Sha)).ToList()
        }).Where(version => version.Changes.Count > 0).ToList();
        VersionList.ItemsSource = _shown;
        var count = _shown.Sum(version => version.Changes.Count);
        StatusText.Text = $"{count} change{(count == 1 ? "" : "s")} in {_shown.Count} version{(_shown.Count == 1 ? "" : "s")}";
        if (_all.Count > 0)
        {
            EmptyText.Text = "No change matches the search and dates.";
            EmptyText.Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void Filter_Changed(object sender, RoutedEventArgs e)
    {
        if (IsLoaded) Apply();
    }

    private void Date_ValidationError(object? sender, DatePickerDateValidationErrorEventArgs e)
    {
        // The typed text stays in the box so it can be corrected.
        e.ThrowException = false;
        FilterError.Text = $"“{e.Text}” is not a date. Type it like {DateTime.Today.ToString("d", CultureInfo.CurrentCulture)}, or pick one from the calendar.";
        FilterError.Visibility = Visibility.Visible;
    }

    private string RangeText()
    {
        var from = FromPicker.SelectedDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "the beginning";
        var to = ToPicker.SelectedDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "now";
        return $"from {from} to {to}" + (SearchBox.Text.Length > 0 ? $", matching “{SearchBox.Text}”" : string.Empty);
    }

    private string Markdown()
    {
        var text = new StringBuilder().AppendLine("# Download Manager changelog").AppendLine().AppendLine($"Changes {RangeText()}.").AppendLine();
        foreach (var version in _shown)
        {
            text.AppendLine($"## {version.Title} ({version.DateText})").AppendLine();
            foreach (var change in version.Changes) text.AppendLine($"- **{change.Category}** {change.Subject} (`{change.Sha}`)");
            text.AppendLine();
        }
        return text.ToString();
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(Markdown());
            StatusText.Text = "Copied the shown changes.";
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            StatusText.Text = "The clipboard is busy. Try again.";
        }
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog { Title = "Export the changelog", FileName = "changelog", Filter = "Markdown (*.md)|*.md|JSON (*.json)|*.json|CSV (*.csv)|*.csv" };
        if (dialog.ShowDialog(this) != true) return;
        var content = dialog.FilterIndex switch
        {
            2 => JsonSerializer.Serialize(new { range = RangeText(), versions = _shown }, new JsonSerializerOptions { WriteIndented = true }),
            3 => "version,date,category,subject,sha\n" + string.Join("\n", _shown.SelectMany(version => version.Changes.Select(change =>
                     string.Join(",", version.Version, change.Date.ToString("o", CultureInfo.InvariantCulture), change.Category, "\"" + change.Subject.Replace("\"", "\"\"") + "\"", change.Sha)))),
            _ => Markdown()
        };
        try
        {
            File.WriteAllText(dialog.FileName, content, new UTF8Encoding(false));
            StatusText.Text = $"Exported to {Path.GetFileName(dialog.FileName)}.";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            StatusText.Text = "Could not export: " + exception.Message;
        }
    }

    private void Commit_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is string url && url.StartsWith("https://github.com/", StringComparison.Ordinal))
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.F)
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
            e.Handled = true;
        }
    }
}
