using DownloadManager.App.Settings;

namespace DownloadManager.App.Machines;

/// <summary>An entry in a "Download with" list: this PC, or one configured download machine.</summary>
public sealed record MachineChoice(string? MachineId, string Label)
{
    public override string ToString() => Label;

    public static IReadOnlyList<MachineChoice> From(SettingsStore settings) =>
        [new MachineChoice(null, "This PC"), .. settings.Current.Machines.Select(machine => new MachineChoice(machine.Id, $"{machine.Name} · {machine.KindLabel}"))];
}
