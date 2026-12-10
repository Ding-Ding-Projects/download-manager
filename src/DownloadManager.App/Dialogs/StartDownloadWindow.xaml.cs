using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using DownloadManager.App.Machines;
using DownloadManager.App.Settings;
using DownloadManager.App.Theme;
using DownloadManager.Core.Downloads;
using Microsoft.Win32;

namespace DownloadManager.App.Dialogs;

public partial class StartDownloadWindow : Window
{
    private readonly DownloadCandidate _candidate;
    private readonly SettingsStore _settings;
    private bool _destinationEdited;

    public DownloadRequest? Request { get; private set; }

    public StartDownloadWindow(DownloadCandidate candidate, SettingsStore settings)
    {
        InitializeComponent();
        WindowFrame.Attach(this);
        System.ComponentModel.DependencyPropertyDescriptor
            .FromProperty(TextBlock.TextProperty, typeof(TextBlock))
            .AddValueChanged(ValidationText, (_, _) =>
            {
                if (!string.IsNullOrEmpty(ValidationText.Text)) Motion.Shake(FormCard);
            });
        _candidate = candidate;
        _settings = settings;
        FileNameText.Text = candidate.FileName;
        SourceText.Text = candidate.Source.AbsoluteUri;
        CategoryBox.ItemsSource = Enum.GetValues<DownloadCategory>();
        CategoryBox.SelectedItem = DownloadClassifier.From(candidate);
        LaterDatePicker.SelectedDate = DateTime.Today;
        MachineBox.ItemsSource = MachineChoice.From(settings);
        MachineBox.SelectedIndex = 0;
        UpdateDestinationForCategory();
    }

    private void CategoryBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded) UpdateDestinationForCategory();
    }

    private void DestinationBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (IsLoaded) _destinationEdited = true;
    }

    private void UpdateDestinationForCategory()
    {
        if (_destinationEdited || CategoryBox.SelectedItem is not DownloadCategory category) return;
        var folder = _settings.Current.FolderFor(category);
        DestinationBox.Text = Path.Combine(folder, _candidate.FileName);
        DestinationHint.Text = $"Default folder for {category}: {folder}";
        _destinationEdited = false;
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var category = CategoryBox.SelectedItem is DownloadCategory selected ? selected : DownloadCategory.Other;
        var folder = _settings.Current.FolderFor(category);
        var dialog = new SaveFileDialog
        {
            Title = "Choose download destination",
            FileName = Path.GetFileName(DestinationBox.Text),
            InitialDirectory = Directory.Exists(Path.GetDirectoryName(DestinationBox.Text))
                ? Path.GetDirectoryName(DestinationBox.Text)
                : folder,
            OverwritePrompt = true,
            CheckPathExists = true,
            AddExtension = false
        };
        if (dialog.ShowDialog(this) != true) return;
        DestinationBox.Text = dialog.FileName;
        _destinationEdited = true;
    }

    private void Download_Click(object sender, RoutedEventArgs e) => Accept(null);

    private void DownloadLater_Click(object sender, RoutedEventArgs e)
    {
        ValidationText.Text = string.Empty;
        if (LaterDatePicker.SelectedDate is not DateTime date ||
            !TimeOnly.TryParse(LaterTimeBox.Text, CultureInfo.InvariantCulture, out var time))
        {
            ValidationText.Text = "Choose a date and enter a local time in 24-hour HH:mm format.";
            return;
        }

        var localTime = DateTime.SpecifyKind(date.Date + time.ToTimeSpan(), DateTimeKind.Local);
        var notBefore = new DateTimeOffset(localTime);
        if (notBefore <= DateTimeOffset.Now)
        {
            ValidationText.Text = "Choose a future local time.";
            return;
        }
        Accept(notBefore);
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        Request = null;
        DialogResult = false;
    }

    private void Accept(DateTimeOffset? notBefore)
    {
        ValidationText.Text = string.Empty;
        if (CategoryBox.SelectedItem is not DownloadCategory category)
        {
            ValidationText.Text = "Choose a download category.";
            return;
        }
        if (string.IsNullOrWhiteSpace(DestinationBox.Text))
        {
            ValidationText.Text = "Choose where to save the file.";
            return;
        }
        try
        {
            var destination = Path.GetFullPath(DestinationBox.Text.Trim());
            if (string.IsNullOrWhiteSpace(Path.GetFileName(destination)))
            {
                ValidationText.Text = "Enter a file name as part of the destination.";
                return;
            }
            Request = new DownloadRequest(
                _candidate.Source,
                Path.GetFileName(destination),
                destination,
                category,
                _candidate.Referrer,
                _candidate.ExpectedBytes,
                notBefore,
                (MachineBox.SelectedItem as MachineChoice)?.MachineId);
            DialogResult = true;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            ValidationText.Text = "The destination path is not valid.";
        }
    }
}
