using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DownloadManager.App.Theme;
using Microsoft.Win32;

namespace DownloadManager.App.Settings;

/// <summary>Every settings change, with search, export and restoring a setting to the value it had before a change.</summary>
public partial class SettingsHistoryWindow : Window
{
    private readonly SettingsStore _settings;
    private readonly Action _applied;
    private List<SettingsChange> _shown = [];

    public SettingsHistoryWindow(SettingsStore settings, Action applied)
    {
        InitializeComponent();
        WindowFrame.Attach(this);
        _settings = settings;
        _applied = applied;
        SettingsHistory.Instance.Changed += (_, _) => Dispatcher.BeginInvoke(Apply);
        Loaded += (_, _) =>
        {
            Apply();
            SearchBox.Focus();
        };
    }

    private void Apply()
    {
        var search = SearchMatcher.Create(SearchBox.Text, RegexToggle.IsChecked == true);
        FilterError.Text = search.Error ?? string.Empty;
        FilterError.Visibility = search.Error is null ? Visibility.Collapsed : Visibility.Visible;
        var all = SettingsHistory.Instance.Items;
        _shown = all.Where(change => search.Matches(change.Title, change.Setting, change.Before, change.After, change.TimeText)).ToList();
        ChangeGrid.ItemsSource = _shown;
        StatusText.Text = all.Count == 0
            ? "No changes yet. Every settings change is kept here, on this PC only."
            : $"{_shown.Count} of {all.Count} change{(all.Count == 1 ? "" : "s")}";
    }

    private void Filter_Changed(object sender, RoutedEventArgs e)
    {
        if (IsLoaded) Apply();
    }

    private void ChangeGrid_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
        RestoreButton.IsEnabled = ChangeGrid.SelectedItems.Count == 1 && ChangeGrid.SelectedItem is SettingsChange { Restorable: true };

    private void Restore_Click(object sender, RoutedEventArgs e)
    {
        if (ChangeGrid.SelectedItem is not SettingsChange { Restorable: true, Before: { } before } change) return;
        try
        {
            _settings.Save(_settings.WithSetting(change.Setting, before));
            _applied();
            StatusText.Text = $"{change.Title} is back to {change.BeforeText}. The restore is in the history too, so it can be undone the same way.";
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            StatusText.Text = "The earlier value could not be restored: " + exception.Message;
        }
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        var selected = ChangeGrid.SelectedItems.Cast<SettingsChange>().ToList();
        if (selected.Count == 0)
        {
            StatusText.Text = "Select the changes to remove from the history first.";
            return;
        }
        if (!Safety.SuperConfirmWindow.Ask(RemoveButton, $"Remove {selected.Count} change{(selected.Count == 1 ? "" : "s")} from the history",
                "The history entries are deleted. Your current settings do not change.", "There is no undo: removed entries cannot be restored."))
            return;
        SettingsHistory.Instance.Remove(selected);
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog { Title = "Export the settings history", FileName = "settings-history", Filter = "CSV (*.csv)|*.csv|JSON (*.json)|*.json" };
        if (dialog.ShowDialog(this) != true) return;
        string Quote(string? value) => "\"" + (value ?? string.Empty).Replace("\"", "\"\"") + "\"";
        var content = dialog.FilterIndex == 2
            ? JsonSerializer.Serialize(_shown, new JsonSerializerOptions { WriteIndented = true })
            : "time,setting,before,after\n" + string.Join("\n", _shown.Select(change =>
                string.Join(",", Quote(change.Time.ToString("o")), Quote(change.Setting), Quote(change.Before), Quote(change.After))));
        try
        {
            File.WriteAllText(dialog.FileName, content, new UTF8Encoding(false));
            StatusText.Text = $"Exported {_shown.Count} change{(_shown.Count == 1 ? "" : "s")} to {Path.GetFileName(dialog.FileName)}.";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            StatusText.Text = "Could not export: " + exception.Message;
        }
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
