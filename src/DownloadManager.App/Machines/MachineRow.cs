using System.ComponentModel;
using DownloadManager.Core.Machines;

namespace DownloadManager.App.Machines;

/// <summary>One machine card in the download machines window.</summary>
public sealed class MachineRow(DownloadMachine machine) : INotifyPropertyChanged
{
    private string _status = "Not checked";
    private string _detail = "Choose Test to check the connection.";
    private string _vpn = machine.SupportsNordVpn && machine.UseNordVpn ? $"NordVPN · {machine.NordVpnCountry}" : string.Empty;
    private bool _online;
    private bool _visible = true;

    public event PropertyChangedEventHandler? PropertyChanged;

    public DownloadMachine Machine { get; } = machine;
    public string Name => Machine.Name;
    public string KindLabel => Machine.KindLabel;
    public string Address => Machine.Address;
    public bool HasVpn => _vpn.Length > 0;
    public string Status { get => _status; set { _status = value; Raise(nameof(Status)); } }
    public string Detail { get => _detail; set { _detail = value; Raise(nameof(Detail)); } }
    public string Vpn { get => _vpn; set { _vpn = value; Raise(nameof(Vpn)); Raise(nameof(HasVpn)); } }
    public bool Online { get => _online; set { _online = value; Raise(nameof(Online)); } }
    public bool Visible { get => _visible; set { _visible = value; Raise(nameof(Visible)); } }

    private void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
