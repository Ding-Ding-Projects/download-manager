using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using DownloadManager.Core.LinkGrabber;

namespace DownloadManager.App.Grabber;

/// <summary>A group of grabbed links that share a destination folder.</summary>
public sealed class GrabbedPackage : INotifyPropertyChanged
{
    private string _name;
    private string _folder;
    private bool _expanded = true;
    private bool _visible = true;
    private bool _prestarted;

    public GrabbedPackage(string key, string name, string folder)
    {
        Key = key;
        _name = name;
        _folder = folder;
        Links.CollectionChanged += (_, e) =>
        {
            if (e.NewItems is not null)
                foreach (GrabbedLink link in e.NewItems) link.PropertyChanged += Link_PropertyChanged;
            if (e.OldItems is not null)
                foreach (GrabbedLink link in e.OldItems) link.PropertyChanged -= Link_PropertyChanged;
            RaiseSummary();
        };
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Key { get; }
    public ObservableCollection<GrabbedLink> Links { get; } = [];
    public string Name { get => _name; set => Set(ref _name, value); }
    public string Folder { get => _folder; set => Set(ref _folder, value); }
    public bool Expanded { get => _expanded; set => Set(ref _expanded, value); }
    public bool Visible { get => _visible; set => Set(ref _visible, value); }
    /// <summary>True when some of this package already started; its remaining parts start as soon as they are found.</summary>
    public bool Prestarted { get => _prestarted; set => Set(ref _prestarted, value); }

    /// <summary>True when every link is selected, false when none is, and null for a mix.</summary>
    public bool? AllSelected
    {
        get
        {
            if (Links.Count == 0) return false;
            var selected = Links.Count(link => link.Selected);
            return selected == 0 ? false : selected == Links.Count ? true : null;
        }
        set
        {
            var target = value != false;
            foreach (var link in Links) link.Selected = target;
        }
    }

    public string Summary
    {
        get
        {
            var known = Links.Where(link => link.Size is not null).Sum(link => link.Size!.Value);
            var files = Links.Count == 1 ? "1 file" : $"{Links.Count} files";
            return known > 0 ? $"{files} · {GrabbedLink.FormatBytes(known)}" : files;
        }
    }

    private void Link_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(GrabbedLink.Selected) or nameof(GrabbedLink.Size)) RaiseSummary();
    }

    private void RaiseSummary()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Summary)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(AllSelected)));
    }

    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
