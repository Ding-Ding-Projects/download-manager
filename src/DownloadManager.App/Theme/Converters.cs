using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using DownloadManager.Core.Downloads;

namespace DownloadManager.App.Theme;

/// <summary>Maps a transfer state to the brush used for its pill and progress bar.</summary>
public sealed class StateBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var key = value switch
        {
            DownloadState.Downloading => "AccentBrush",
            DownloadState.Paused => "WarmBrush",
            DownloadState.Deferred => "WarmBrush",
            DownloadState.Completed => "SuccessBrush",
            DownloadState.Failed => "DangerBrush",
            _ => "MutedBrush"
        };
        return Application.Current.TryFindResource(key) as Brush ?? Brushes.Gray;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}

/// <summary>Maps a transfer state to short, readable wording.</summary>
public sealed class StateLabelConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        DownloadState.Queued => "Queued",
        DownloadState.Downloading => "Downloading",
        DownloadState.Paused => "Paused",
        DownloadState.Completed => "Done",
        DownloadState.Failed => "Needs attention",
        DownloadState.Canceled => "Canceled",
        DownloadState.Deferred => "Scheduled",
        _ => value?.ToString() ?? string.Empty
    };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}

/// <summary>Maps a category to a Segoe Fluent Icons glyph.</summary>
public sealed class CategoryGlyphConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        DownloadCategory.Software => "",
        DownloadCategory.Video => "",
        DownloadCategory.Audio => "",
        DownloadCategory.Documents => "",
        DownloadCategory.Archives => "",
        DownloadCategory.Images => "",
        _ => ""
    };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}

/// <summary>Maps a LinkGrabber check result to the brush used for its status pill.</summary>
public sealed class LinkStatusBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var key = value switch
        {
            DownloadManager.Core.LinkGrabber.LinkStatus.Online => "SuccessBrush",
            DownloadManager.Core.LinkGrabber.LinkStatus.Offline => "DangerBrush",
            DownloadManager.Core.LinkGrabber.LinkStatus.NeedsBrowser => "WarmBrush",
            DownloadManager.Core.LinkGrabber.LinkStatus.Checking => "SkyBrush",
            _ => "WarmBrush"
        };
        return Application.Current.TryFindResource(key) as Brush ?? Brushes.Gray;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}
