using System.ComponentModel;
using System.Globalization;
using System.Windows.Data;
using DownloadManager.Core.Downloads;
using DownloadManager.Core.LinkGrabber;

namespace DownloadManager.App.Theme;

/// <summary>A clock the queue's package headers bind to, so their totals refresh once a second.</summary>
public static class Ticker
{
    private static int _tick;

    public static event EventHandler<PropertyChangedEventArgs>? StaticPropertyChanged;

    public static int Tick
    {
        get => _tick;
        set
        {
            _tick = value;
            StaticPropertyChanged?.Invoke(null, new PropertyChangedEventArgs(nameof(Tick)));
        }
    }
}

/// <summary>Turns a queue package group into "2 of 5 done · 1.4 GB of 3.2 GB · 4.1 MB/s".</summary>
public sealed class PackageGroupSummaryConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object? parameter, CultureInfo culture)
    {
        if (values.Length == 0 || values[0] is not CollectionViewGroup group) return string.Empty;
        var items = group.Items.OfType<DownloadItem>().ToList();
        var done = items.Count(item => item.State == DownloadState.Completed);
        var received = items.Sum(item => item.ReceivedBytes);
        var total = items.All(item => item.TotalBytes is not null) ? items.Sum(item => item.TotalBytes ?? 0) : (long?)null;
        var speed = items.Where(item => item.State == DownloadState.Downloading).Sum(item => item.BytesPerSecond);
        var parts = new List<string> { $"{done} of {items.Count} done" };
        parts.Add(total is { } size ? $"{GrabbedLink.FormatBytes(received)} of {GrabbedLink.FormatBytes(size)}" : $"{GrabbedLink.FormatBytes(received)} received");
        if (speed > 0) parts.Add($"{GrabbedLink.FormatBytes((long)speed)}/s");
        if (items.Any(item => item.State == DownloadState.Failed)) parts.Add($"{items.Count(item => item.State == DownloadState.Failed)} failed");
        return string.Join(" · ", parts);
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>The combined progress of a queue package group, from 0 to 1.</summary>
public sealed class PackageGroupProgressConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object? parameter, CultureInfo culture)
    {
        if (values.Length == 0 || values[0] is not CollectionViewGroup group) return 0d;
        var items = group.Items.OfType<DownloadItem>().ToList();
        var total = items.Sum(item => item.TotalBytes ?? 0);
        if (total <= 0) return items.Count == 0 ? 0d : (double)items.Count(item => item.State == DownloadState.Completed) / items.Count;
        return Math.Clamp((double)items.Sum(item => item.ReceivedBytes) / total, 0, 1);
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
