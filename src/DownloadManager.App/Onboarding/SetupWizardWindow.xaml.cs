using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Input;
using DownloadManager.App.Settings;
using DownloadManager.App.Shell;
using DownloadManager.App.Theme;

namespace DownloadManager.App.Onboarding;

/// <summary>
/// The first-run setup. Each step applies its setting when Next is pressed and shows the result; closing part way
/// saves the step so setup resumes there. Optional steps can be skipped. Finishing opens the main window's queue.
/// </summary>
public partial class SetupWizardWindow : Window
{
    private const int Steps = 6;
    private readonly SettingsStore _settings;
    private readonly FrameworkElement[] _pages;
    private readonly (string Title, string Intro, bool Optional)[] _text =
    [
        ("Welcome", "A few choices, and downloads are ready to go.", false),
        ("Where should downloads go?", "Choose the folder new downloads are saved in.", false),
        ("Catch downloads from your browser", "Send links and downloads from Chrome, Edge or Brave straight to the queue.", true),
        ("How should the app start?", "Choose whether it starts with Windows and where it waits.", true),
        ("How fast?", "Set how many files download at once and an optional speed cap.", true),
        ("You're set", "Everything below is saved. Change any of it in Settings.", false)
    ];
    private readonly SortedDictionary<int, string> _done = [];
    private int _step;

    public SetupWizardWindow(SettingsStore settings, int startStep)
    {
        InitializeComponent();
        WindowFrame.Attach(this);
        _settings = settings;
        _pages = [WelcomePage, FolderPage, ExtensionPage, StartupPage, SpeedPage, DonePage];
        var current = settings.Current;
        FolderBox.Text = current.DownloadRoot;
        StartWithWindowsBox.IsChecked = current.StartWithWindows;
        StartMinimizedBox.IsChecked = current.StartMinimized;
        CloseToTrayBox.IsChecked = current.CloseToTray;
        ParallelSlider.Value = current.Limits.MaxParallelDownloads;
        SpeedCapBox.Text = (current.Limits.GlobalSpeedLimitBytesPerSecond / 1048576.0).ToString("0.##", CultureInfo.CurrentCulture);
        Show(Math.Clamp(startStep, 0, Steps - 1));
    }

    /// <summary>True when the setup reached the end and the person asked for the tour.</summary>
    public bool StartTour { get; private set; }

    private void Show(int step)
    {
        _step = step;
        for (var index = 0; index < _pages.Length; index++) _pages[index].Visibility = index == step ? Visibility.Visible : Visibility.Collapsed;
        var (title, intro, optional) = _text[step];
        StepCounter.Text = $"STEP {step + 1} OF {Steps}";
        StepProgress.Value = step + 1;
        StepTitle.Text = title;
        StepIntro.Text = intro;
        OptionalText.Visibility = optional ? Visibility.Visible : Visibility.Collapsed;
        SkipButton.Visibility = optional ? Visibility.Visible : Visibility.Collapsed;
        BackButton.IsEnabled = step > 0;
        NextButton.Content = step == Steps - 1 ? "_Open Download Manager" : "_Next";
        if (step == Steps - 1)
        {
            Result(_done.Count == 0 ? "Nothing was changed; the defaults are in place." : string.Join(Environment.NewLine, _done.Values.Select(line => "\u2713 " + line)), false);
        }
        else ResultCard.Visibility = Visibility.Collapsed;
        if (Motion.Enabled) Motion.Entrance(_pages[step], 0, 16);
        SaveProgress(step);
    }

    private void Result(string text, bool problem)
    {
        ResultText.Text = text;
        ResultText.Foreground = (System.Windows.Media.Brush)FindResource(problem ? "WarmBrush" : "InkBrush");
        ResultCard.Visibility = Visibility.Visible;
    }

    private void SaveProgress(int step)
    {
        try { _settings.Save(_settings.Current with { SetupResumeStep = step }); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    /// <summary>Applies the current step. Returns false, with the reason shown, when the step cannot be applied.</summary>
    private bool Apply()
    {
        switch (_step)
        {
            case 1:
            {
                var folder = FolderBox.Text.Trim();
                if (folder.Length == 0 || !Path.IsPathFullyQualified(folder))
                {
                    Result("Enter a full folder path, such as C:\\Users\\you\\Downloads.", true);
                    return false;
                }
                try
                {
                    Directory.CreateDirectory(folder);
                    var probe = Path.Combine(folder, $".write-check-{Guid.NewGuid():N}");
                    File.WriteAllText(probe, string.Empty);
                    File.Delete(probe);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
                {
                    Result($"That folder cannot be used: {exception.Message}", true);
                    return false;
                }
                _settings.Save(_settings.Current with { DownloadRoot = folder });
                Record($"Downloads are saved in {folder}");
                return true;
            }
            case 3:
            {
                var updated = _settings.Current with
                {
                    StartWithWindows = StartWithWindowsBox.IsChecked == true,
                    StartMinimized = StartMinimizedBox.IsChecked == true,
                    CloseToTray = CloseToTrayBox.IsChecked == true
                };
                if (StartupRegistration.Apply(updated.StartWithWindows) is { } problem)
                {
                    Result(problem, true);
                    return false;
                }
                _settings.Save(updated);
                Record(updated.StartWithWindows ? "Starts with Windows" : "Does not start with Windows");
                return true;
            }
            case 4:
            {
                if (!double.TryParse(SpeedCapBox.Text.Trim(), NumberStyles.Float, CultureInfo.CurrentCulture, out var cap) || cap < 0 || cap > 100000)
                {
                    Result("Enter a speed cap in MiB/s from 0 to 100000, or 0 for no cap.", true);
                    return false;
                }
                var limits = _settings.Current.Limits with
                {
                    MaxParallelDownloads = (int)ParallelSlider.Value,
                    GlobalSpeedLimitBytesPerSecond = (long)(cap * 1048576)
                };
                _settings.Save(_settings.Current with { Limits = limits });
                Record($"{limits.MaxParallelDownloads} downloads at once, " + (cap > 0 ? $"capped at {cap:0.##} MiB/s" : "no speed cap"));
                return true;
            }
            default:
                return true;
        }
    }

    private void Record(string line) => _done[_step] = line;

    private void InstallExtension_Click(object sender, RoutedEventArgs e)
    {
        var result = Browser.ExtensionInstaller.Install();
        if (result.Problem is { } problem)
        {
            Result($"The extension was not installed: {problem}", true);
            return;
        }
        Record("Browser extension registered for " + string.Join(", ", result.RegisteredFor));
        Result("Registered for " + string.Join(", ", result.RegisteredFor) + ". In the browser page that opened, turn on Developer mode and load the folder " + result.ExtensionFolder + ".", false);
        InstallExtensionButton.Content = "Installed. _Install again";
    }

    private void Next_Click(object sender, RoutedEventArgs e)
    {
        if (!Apply()) return;
        if (_step == Steps - 1)
        {
            StartTour = TourBox.IsChecked == true;
            _settings.Save(_settings.Current with { SetupCompleted = true, SetupResumeStep = 0 });
            DialogResult = true;
            return;
        }
        Show(_step + 1);
    }

    private void Skip_Click(object sender, RoutedEventArgs e) => Show(_step + 1);

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        if (_step > 0) Show(_step - 1);
    }

    private void Later_Click(object sender, RoutedEventArgs e) => DialogResult = false;

    private void BrowseFolder_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "Choose where downloads are saved" };
        if (dialog.ShowDialog(this) == true) FolderBox.Text = dialog.FolderName;
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            DialogResult = false;
            e.Handled = true;
        }
    }
}
