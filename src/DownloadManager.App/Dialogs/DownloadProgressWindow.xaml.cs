using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using DownloadManager.App.Theme;
using DownloadManager.Core.Downloads;

namespace DownloadManager.App.Dialogs;

public partial class DownloadProgressWindow : Window
{
    private readonly DownloadItem _item;
    private readonly DownloadCoordinator _coordinator;
    private DownloadState? _shownState;

    public DownloadProgressWindow(DownloadItem item, DownloadCoordinator coordinator)
    {
        InitializeComponent();
        WindowFrame.Attach(this);
        _item = item;
        _coordinator = coordinator;
        Title = $"Download progress - {item.FileName}";
        FileNameText.Text = item.FileName;
        SourceText.Text = item.Source.AbsoluteUri;
        DestinationText.Text = item.Destination;
        CategoryText.Text = item.Category.ToString();
        _item.PropertyChanged += Item_PropertyChanged;
        UpdateSurface();
    }

    private void Item_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        Dispatcher.BeginInvoke(UpdateSurface);
    }

    private void Window_Loaded(object sender, RoutedEventArgs e) => UpdateSurface();

    private void UpdateSurface()
    {
        StateText.Text = _item.State switch
        {
            DownloadState.Queued => "Waiting for a transfer slot",
            DownloadState.Downloading => "Downloading",
            DownloadState.Paused => "Paused",
            DownloadState.Completed => "Download complete",
            DownloadState.Failed => "Download failed",
            DownloadState.Canceled => "Download canceled",
            DownloadState.Deferred => "Scheduled for later",
            _ => _item.State.ToString()
        };
        if (_item.State == DownloadState.Downloading && !string.IsNullOrWhiteSpace(_item.RetryStatus))
            StateText.Text = _item.RetryStatus;
        BytesText.Text = _item.State == DownloadState.Paused && !string.IsNullOrWhiteSpace(_item.RetryStatus)
            ? "Retry pending; transfer paused."
            : _item.SizeText;
        PercentText.Text = _item.ProgressText;
        RateText.Text = _item.RateText;
        RemainingText.Text = _item.RemainingText;
        TransferProgress.IsIndeterminate = _item.Progress is null && _item.State == DownloadState.Downloading;
        TransferProgress.Value = _item.Progress ?? 0;
        ErrorText.Text = _item.Error ?? string.Empty;
        ErrorPanel.Visibility = string.IsNullOrWhiteSpace(_item.Error) ? Visibility.Collapsed : Visibility.Visible;

        var active = _item.State is DownloadState.Queued or DownloadState.Downloading or DownloadState.Paused or DownloadState.Deferred;
        PauseButton.Visibility = _item.State == DownloadState.Downloading ? Visibility.Visible : Visibility.Collapsed;
        ResumeButton.Visibility = _item.State == DownloadState.Paused ? Visibility.Visible : Visibility.Collapsed;
        CancelButton.IsEnabled = active;
        CancelButton.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
        UpdateChunks();
        ExtractionPanel.Visibility = string.IsNullOrEmpty(_item.ExtractionStatus) ? Visibility.Collapsed : Visibility.Visible;
        ExtractionText.Text = _item.ExtractionStatus ?? string.Empty;
        ApplyStateVisuals();
    }

    private void UpdateChunks()
    {
        var chunks = _item.ChunkProgress;
        ChunkPanel.Visibility = chunks.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        if (chunks.Count <= 1) return;
        var done = chunks.Count(value => value >= 1);
        ChunkSummaryText.Text = $"{chunks.Count} parallel connections · {done} finished";
        ChunkList.ItemsSource = chunks.Select((value, index) => new ChunkRow($"Chunk {index + 1}", value, $"{value:P0}")).ToArray();
    }

    private sealed record ChunkRow(string Label, double Value, string Percent);

    private void ApplyStateVisuals()
    {
        var previous = _shownState;
        _shownState = _item.State;
        var (glyph, brushKey, softKey) = _item.State switch
        {
            DownloadState.Completed => ("\uE73E", "SuccessBrush", "SuccessSoftBrush"),
            DownloadState.Failed => ("\uE783", "DangerBrush", "DangerSoftBrush"),
            DownloadState.Paused or DownloadState.Deferred => ("\uE769", "WarmBrush", "WarmSoftBrush"),
            DownloadState.Canceled => ("\uE711", "MutedBrush", "ButtonBrush"),
            _ => ("\uE896", "AccentBrush", "AccentSoftBrush")
        };
        StateGlyph.Text = glyph;
        StateGlyph.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty, brushKey);
        StateBadge.SetResourceReference(System.Windows.Controls.Border.BackgroundProperty, softKey);
        TransferProgress.SetResourceReference(System.Windows.Controls.Control.ForegroundProperty, brushKey);

        if (previous == _item.State || previous is null) return;
        switch (_item.State)
        {
            case DownloadState.Completed:
                Motion.Pop(StateBadge);
                Motion.Ripple(BurstRing, 2.0, 900);
                break;
            case DownloadState.Failed:
                Motion.Shake(DetailCard);
                Motion.Entrance(ErrorPanel, 120, 10);
                break;
            default:
                Motion.Pop(StateBadge);
                break;
        }
    }

    private void Pause_Click(object sender, RoutedEventArgs e) => _coordinator.Pause(_item);
    private void Resume_Click(object sender, RoutedEventArgs e) => _coordinator.Resume(_item);
    private void Cancel_Click(object sender, RoutedEventArgs e) => _coordinator.Cancel(_item);
    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Window_Closed(object? sender, EventArgs e) => _item.PropertyChanged -= Item_PropertyChanged;
}
