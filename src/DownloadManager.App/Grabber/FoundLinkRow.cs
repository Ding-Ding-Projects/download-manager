using System.ComponentModel;

namespace DownloadManager.App.Grabber;

/// <summary>A link found in the pasted text, before the user adds it to the LinkGrabber.</summary>
public sealed class FoundLinkRow : INotifyPropertyChanged
{
    private bool _checked;
    private bool _visible = true;

    public FoundLinkRow(Uri source, string fileName, bool duplicate)
    {
        Source = source;
        FileName = fileName;
        IsDuplicate = duplicate;
        _checked = !duplicate;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public Uri Source { get; }
    public string Host => Source.Host;
    public string PathText => Source.PathAndQuery;
    public string FileName { get; }
    public bool IsDuplicate { get; }

    public bool Checked
    {
        get => _checked;
        set { _checked = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Checked))); }
    }

    public bool Visible
    {
        get => _visible;
        set { _visible = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Visible))); }
    }
}
