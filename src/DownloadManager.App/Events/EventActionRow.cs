using System.ComponentModel;
using System.Runtime.CompilerServices;
using DownloadManager.Core.Events;
using EventTrigger = DownloadManager.Core.Events.EventTrigger;

namespace DownloadManager.App.Events;

/// <summary>An editable event action.</summary>
public sealed class EventActionRow : INotifyPropertyChanged
{
    private string _name = "New action";
    private bool _enabled = true;
    private int _triggerIndex;
    private int _actionIndex;
    private string _pattern = string.Empty;
    private string _program = string.Empty;
    private string _arguments = string.Empty;
    private string _message = "Finished {file}";
    private bool _visible = true;

    public event PropertyChangedEventHandler? PropertyChanged;

    public static string[] TriggerOptions { get; } = Enum.GetValues<EventTrigger>().Select(EventContext.Describe).ToArray();
    public static string[] ActionOptions { get; } = ["Run a program", "Show a notification", "Open the folder"];

    public string Name { get => _name; set => Set(ref _name, value); }
    public bool Enabled { get => _enabled; set => Set(ref _enabled, value); }
    public int TriggerIndex { get => _triggerIndex; set => Set(ref _triggerIndex, value); }
    public int ActionIndex
    {
        get => _actionIndex;
        set
        {
            Set(ref _actionIndex, value);
            Raise(nameof(IsProgram));
            Raise(nameof(IsMessage));
        }
    }
    public string Pattern { get => _pattern; set => Set(ref _pattern, value); }
    public string Program { get => _program; set => Set(ref _program, value); }
    public string Arguments { get => _arguments; set => Set(ref _arguments, value); }
    public string Message { get => _message; set => Set(ref _message, value); }
    public bool Visible { get => _visible; set => Set(ref _visible, value); }
    public bool IsProgram => _actionIndex == (int)EventActionKind.RunProgram;
    public bool IsMessage => _actionIndex == (int)EventActionKind.ShowNotification;

    public EventActionRule Build() => new(
        string.IsNullOrWhiteSpace(_name) ? "Action" : _name.Trim(),
        _enabled,
        (EventTrigger)Math.Clamp(_triggerIndex, 0, 4),
        (EventActionKind)Math.Clamp(_actionIndex, 0, 2),
        string.IsNullOrWhiteSpace(_pattern) ? null : _pattern.Trim(),
        IsProgram ? _program.Trim() : null,
        IsProgram ? _arguments.Trim() : null,
        IsMessage ? _message.Trim() : null);

    public static EventActionRow From(EventActionRule rule) => new()
    {
        _name = rule.Name,
        _enabled = rule.Enabled,
        _triggerIndex = (int)rule.Trigger,
        _actionIndex = (int)rule.Action,
        _pattern = rule.Pattern ?? string.Empty,
        _program = rule.Program ?? string.Empty,
        _arguments = rule.Arguments ?? string.Empty,
        _message = rule.Message ?? string.Empty
    };

    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        Raise(name);
    }

    private void Raise(string? name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
