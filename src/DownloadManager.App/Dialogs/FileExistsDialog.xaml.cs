using System.IO;
using System.Windows;
using DownloadManager.App.Settings;
using DownloadManager.App.Theme;
using DownloadManager.Core.LinkGrabber;

namespace DownloadManager.App.Dialogs;

/// <summary>Asks what to do when a download's destination already exists.</summary>
public partial class FileExistsDialog : Window
{
    public FileExistsDialog(string path, long? newBytes, string renamedPath)
    {
        InitializeComponent();
        WindowFrame.Attach(this);
        PathText.Text = path;
        var existing = new FileInfo(path);
        ExistingText.Text = existing.Exists ? $"{GrabbedLink.FormatBytes(existing.Length)} · {existing.LastWriteTime:g}" : "Not found";
        NewText.Text = newBytes is { } bytes ? GrabbedLink.FormatBytes(bytes) : "Size not known yet";
        RenameText.Text = $"Keep both saves the new file as {Path.GetFileName(renamedPath)}.";
    }

    public FileExistsPolicy Choice { get; private set; } = FileExistsPolicy.Skip;
    public bool ApplyToAll => ApplyToAllBox.IsChecked == true;

    private void Skip_Click(object sender, RoutedEventArgs e) { Choice = FileExistsPolicy.Skip; DialogResult = true; }
    private void Overwrite_Click(object sender, RoutedEventArgs e) { Choice = FileExistsPolicy.Overwrite; DialogResult = true; }
    private void KeepBoth_Click(object sender, RoutedEventArgs e) { Choice = FileExistsPolicy.KeepBoth; DialogResult = true; }
}
