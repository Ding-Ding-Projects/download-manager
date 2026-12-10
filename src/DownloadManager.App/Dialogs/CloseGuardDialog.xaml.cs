using System.Windows;
using DownloadManager.App.Theme;

namespace DownloadManager.App.Dialogs;

public enum CloseChoice
{
    Cancel,
    MinimizeToTray,
    Exit
}

/// <summary>Asks before the main window closes, so downloads are not stopped by accident.</summary>
public partial class CloseGuardDialog : Window
{
    public CloseGuardDialog(int running)
    {
        InitializeComponent();
        WindowFrame.Attach(this);
        RunningText.Text = running switch
        {
            0 => "No downloads are running right now.",
            1 => "1 download is still running.",
            _ => $"{running} downloads are still running."
        };
    }

    public CloseChoice Choice { get; private set; } = CloseChoice.Cancel;
    public bool AlwaysMinimize => AlwaysMinimizeBox.IsChecked == true;

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void Exit_Click(object sender, RoutedEventArgs e)
    {
        Choice = CloseChoice.Exit;
        DialogResult = true;
    }

    private void Minimize_Click(object sender, RoutedEventArgs e)
    {
        Choice = CloseChoice.MinimizeToTray;
        DialogResult = true;
    }
}
