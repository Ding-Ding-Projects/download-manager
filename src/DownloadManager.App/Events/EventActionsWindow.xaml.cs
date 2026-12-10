using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using DownloadManager.App.Settings;
using DownloadManager.App.Theme;
using DownloadManager.Core.Events;
using EventTrigger = DownloadManager.Core.Events.EventTrigger;

namespace DownloadManager.App.Events;

/// <summary>Edits the event actions and the finished-download cleanup.</summary>
public partial class EventActionsWindow : Window
{
    private readonly SettingsStore _settings;
    private readonly ObservableCollection<EventActionRow> _rows = [];
    private SearchMatcher _search = SearchMatcher.Everything;

    public EventActionsWindow(SettingsStore settings)
    {
        InitializeComponent();
        WindowFrame.Attach(this);
        _settings = settings;
        foreach (var rule in settings.Current.EventActions) Track(EventActionRow.From(rule));
        RuleList.ItemsSource = _rows;
        _rows.CollectionChanged += (_, _) => Refresh();
        CleanupBox.SelectedIndex = (int)settings.Current.FinishedCleanup;
        Refresh();
    }

    private void Track(EventActionRow row)
    {
        row.PropertyChanged += Row_PropertyChanged;
        _rows.Add(row);
    }

    private void Row_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(EventActionRow.Visible)) Refresh();
    }

    private void Refresh()
    {
        foreach (var row in _rows) row.Visible = _search.Matches(row.Name, row.Pattern, row.Program, row.Arguments, row.Message);
        var hidden = _rows.Count(row => !row.Visible);
        EmptyText.Visibility = _rows.Count == 0 || hidden == _rows.Count ? Visibility.Visible : Visibility.Collapsed;
        EmptyText.Text = _rows.Count == 0 ? "No actions yet. Add one, or start from a preset." : "No action matches the search.";
        var problem = _rows.Select(row => row.Build().Problem).FirstOrDefault(text => text is not null);
        StatusText.Text = problem ?? $"{_rows.Count} action{(_rows.Count == 1 ? "" : "s")}" + (hidden > 0 ? $" · {hidden} hidden by the search" : string.Empty);
        StatusText.Foreground = (System.Windows.Media.Brush)FindResource(problem is null ? "MutedBrush" : "WarmBrush");
    }

    private void Search_Changed(object sender, RoutedEventArgs e)
    {
        _search = SearchMatcher.Create(SearchBox.Text, RegexToggle.IsChecked == true);
        Refresh();
    }

    private void AddRule_Click(object sender, RoutedEventArgs e)
    {
        if (SearchBox.Text.Length > 0) SearchBox.Text = string.Empty;
        Track(new EventActionRow { Name = $"Action {_rows.Count + 1}", ActionIndex = (int)EventActionKind.ShowNotification });
    }

    private void Preset_Click(object sender, RoutedEventArgs e)
    {
        var row = ((sender as FrameworkElement)?.Tag as string) switch
        {
            "package" => new EventActionRow { Name = "Package finished", TriggerIndex = (int)EventTrigger.PackageFinished, ActionIndex = (int)EventActionKind.ShowNotification, Message = "{package} is complete" },
            "extract" => new EventActionRow { Name = "Open extracted folder", TriggerIndex = (int)EventTrigger.ExtractionFinished, ActionIndex = (int)EventActionKind.OpenFolder },
            "scan" => new EventActionRow
            {
                Name = "Scan with Microsoft Defender",
                TriggerIndex = (int)EventTrigger.DownloadFinished,
                ActionIndex = (int)EventActionKind.RunProgram,
                Program = @"C:\Program Files\Windows Defender\MpCmdRun.exe",
                Arguments = "-Scan -ScanType 3 -File {path}"
            },
            _ => null
        };
        if (row is null) return;
        if (SearchBox.Text.Length > 0) SearchBox.Text = string.Empty;
        Track(row);
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not EventActionRow row) return;
        row.PropertyChanged -= Row_PropertyChanged;
        _rows.Remove(row);
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var rules = _rows.Select(row => row.Build()).ToArray();
        if (rules.Select(rule => rule.Problem).FirstOrDefault(text => text is not null) is { } problem)
        {
            StatusText.Text = problem;
            Motion.Shake(StatusText);
            return;
        }
        _settings.Save(_settings.Current with
        {
            EventActions = rules,
            FinishedCleanup = (FinishedCleanup)Math.Clamp(CleanupBox.SelectedIndex, 0, 2)
        });
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) return;
        switch (e.Key)
        {
            case Key.S: Save_Click(this, e); e.Handled = true; break;
            case Key.N: AddRule_Click(this, e); e.Handled = true; break;
            case Key.F: SearchBox.Focus(); SearchBox.SelectAll(); e.Handled = true; break;
        }
    }
}
