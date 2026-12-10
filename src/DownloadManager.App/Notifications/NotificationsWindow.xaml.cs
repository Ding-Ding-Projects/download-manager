using System.Text;
using System.Windows;
using System.Windows.Input;
using DownloadManager.App.Theme;

namespace DownloadManager.App.Notifications;

/// <summary>The history of every message, with search, a kind filter and bulk dismiss.</summary>
public partial class NotificationsWindow : Window
{
    private readonly NotificationCenter _center = NotificationCenter.Instance;
    private List<Notice> _shown = [];

    public NotificationsWindow()
    {
        InitializeComponent();
        WindowFrame.Attach(this);
        _center.Items.CollectionChanged += (_, _) => Apply();
        Loaded += (_, _) =>
        {
            Apply();
            _center.MarkAllRead();
            SearchBox.Focus();
        };
    }

    private void Apply()
    {
        var search = SearchMatcher.Create(SearchBox.Text, RegexToggle.IsChecked == true);
        FilterError.Text = search.Error ?? string.Empty;
        FilterError.Visibility = search.Error is null ? Visibility.Collapsed : Visibility.Visible;
        _shown = _center.Items.Where(notice => KindShown(notice.Kind) && search.Matches(notice.Message, notice.KindLabel, notice.TimeText)).ToList();
        NoticeList.ItemsSource = _shown;
        StatusText.Text = _center.Items.Count == 0
            ? "No messages yet. Everything the app tells you is kept here."
            : $"{_shown.Count} of {_center.Items.Count} message{(_center.Items.Count == 1 ? "" : "s")}";
    }

    private bool KindShown(NoticeKind kind) => kind switch
    {
        NoticeKind.Success => ShowSuccess.IsChecked == true,
        NoticeKind.Warning => ShowWarning.IsChecked == true,
        NoticeKind.Error => ShowError.IsChecked == true,
        _ => ShowInfo.IsChecked == true
    };

    private void Filter_Changed(object sender, RoutedEventArgs e)
    {
        if (IsLoaded) Apply();
    }

    private void SelectAll_Click(object sender, RoutedEventArgs e) => NoticeList.SelectAll();

    private void Dismiss_Click(object sender, RoutedEventArgs e) => DismissSelected();

    private void DismissSelected()
    {
        var selected = NoticeList.SelectedItems.Cast<Notice>().ToList();
        if (selected.Count == 0)
        {
            StatusText.Text = "Select the messages to dismiss first.";
            return;
        }
        if (selected.Count > 1 && !Safety.SuperConfirmWindow.Ask(DismissButton, $"Dismiss {selected.Count} messages",
                $"{selected.Count} messages leave the notification history for good.", "There is no undo."))
            return;
        _center.Remove(selected);
        StatusText.Text = $"Dismissed {selected.Count} message{(selected.Count == 1 ? "" : "s")}.";
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        var text = new StringBuilder();
        foreach (var notice in _shown) text.AppendLine($"{notice.TimeText}\t{notice.KindLabel}\t{notice.Message}");
        try
        {
            Clipboard.SetText(text.ToString());
            StatusText.Text = "Copied the shown messages.";
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            StatusText.Text = "The clipboard is busy. Try again.";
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
        else if (e.Key == Key.Delete && NoticeList.IsKeyboardFocusWithin)
        {
            DismissSelected();
            e.Handled = true;
        }
    }
}
