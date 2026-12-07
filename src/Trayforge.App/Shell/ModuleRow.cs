using System.ComponentModel;
using Trayforge.Core.Modules;

namespace Trayforge.Shell;

internal sealed class ModuleRow : INotifyPropertyChanged
{
    public ModuleRow(ModuleSnapshot snapshot)
    {
        Id = snapshot.Id;
        Name = snapshot.Name;
        Description = snapshot.Description;
        Section = snapshot.SettingsSection;
        Apply(snapshot);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Id { get; }

    public string Name { get; }

    public string Description { get; }

    public ModuleSettingsSection Section { get; }

    public bool IsEnabledInSettings { get; private set; }

    public bool IsLoaded { get; private set; }

    public bool IsActive { get; private set; }

    public string? Fault { get; private set; }

    public string StatusText { get; private set; } = "Off";

    public void Apply(ModuleSnapshot snapshot)
    {
        IsEnabledInSettings = snapshot.IsEnabledInSettings;
        IsLoaded = snapshot.IsLoaded;
        IsActive = snapshot.IsActive;
        Fault = snapshot.Fault;
        StatusText = snapshot.Fault is not null ? "Failed" : snapshot.IsActive ? "Running" : "Off";
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
    }
}
