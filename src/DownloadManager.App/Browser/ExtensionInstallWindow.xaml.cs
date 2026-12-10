using System.Diagnostics;
using System.Windows;
using DownloadManager.App.Theme;

namespace DownloadManager.App.Browser;

/// <summary>Shows what the quick install did and walks through loading the extension in the browser.</summary>
public partial class ExtensionInstallWindow : Window
{
    private readonly ExtensionInstallResult _result;

    public ExtensionInstallWindow(ExtensionInstallResult result)
    {
        InitializeComponent();
        WindowFrame.Attach(this);
        _result = result;
        var browser = result.Browser;
        TitleText.Text = result.Problem is null ? "Almost there" : "Partly set up";
        SummaryText.Text = result.RegisteredFor.Count > 0
            ? $"Native messaging is registered for {string.Join(", ", result.RegisteredFor)}, and the extension is copied to a folder that survives app updates."
            : "The extension files are ready.";
        if (result.Problem is { } problem)
        {
            ProblemBanner.Visibility = Visibility.Visible;
            ProblemText.Text = problem;
        }
        Step1.Text = browser is null
            ? "1. Open your browser's extensions page (chrome://extensions or edge://extensions)."
            : $"1. Open {browser.Name}'s extensions page ({browser.ExtensionsPage}).";
        OpenBrowserButton.Content = browser is null ? "No supported browser found" : $"Open {browser.Name} extensions";
        OpenBrowserButton.IsEnabled = browser is not null;
        FolderBox.Text = result.ExtensionFolder;
        IdText.Text = string.IsNullOrEmpty(result.ExtensionId) ? string.Empty : $"The extension's ID will be {result.ExtensionId}.";
        CopyPath();
    }

    private void CopyPath()
    {
        try
        {
            Clipboard.SetText(_result.ExtensionFolder);
        }
        catch (System.Runtime.InteropServices.COMException)
        {
        }
    }

    private void Copy_Click(object sender, RoutedEventArgs e) => CopyPath();

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo("explorer.exe", $"\"{_result.ExtensionFolder}\"") { UseShellExecute = true }); }
        catch (System.ComponentModel.Win32Exception) { }
    }

    private void OpenBrowser_Click(object sender, RoutedEventArgs e)
    {
        CopyPath();
        if (_result.Browser is { } browser && !ExtensionInstaller.OpenExtensionsPage(browser))
        {
            ProblemBanner.Visibility = Visibility.Visible;
            ProblemText.Text = $"{browser.Name} could not be started. Open {browser.ExtensionsPage} yourself.";
        }
    }

    private void Done_Click(object sender, RoutedEventArgs e) => Close();
}
