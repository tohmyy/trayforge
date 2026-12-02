namespace Trayforge.Core.Modules;

/// <summary>
/// Ordered catalog of module factories. Registration order is the order used by the
/// settings window and the tray menu. Register every factory before constructing a
/// <see cref="ModuleHost"/>.
/// </summary>
public sealed class ModuleRegistry
{
    private readonly object _gate = new();
    private readonly List<IModuleFactory> _order = new();
    private readonly HashSet<string> _ids = new(StringComparer.OrdinalIgnoreCase);

    public void Register(IModuleFactory factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        ModuleIds.ThrowIfInvalid(factory.Id);
        if (string.IsNullOrWhiteSpace(factory.Name))
        {
            throw new ArgumentException($"Module '{factory.Id}' needs a name.", nameof(factory));
        }

        if (string.IsNullOrWhiteSpace(factory.Description))
        {
            throw new ArgumentException($"Module '{factory.Id}' needs a description.", nameof(factory));
        }

        ArgumentNullException.ThrowIfNull(factory.SettingsSection);

        lock (_gate)
        {
            if (!_ids.Add(factory.Id))
            {
                throw new ArgumentException($"Module '{factory.Id}' is already registered.", nameof(factory));
            }

            _order.Add(factory);
        }
    }

    public bool Contains(string moduleId)
    {
        if (string.IsNullOrWhiteSpace(moduleId))
        {
            return false;
        }

        lock (_gate)
        {
            return _ids.Contains(moduleId);
        }
    }

    public IReadOnlyList<IModuleFactory> Factories
    {
        get
        {
            lock (_gate)
            {
                return _order.ToArray();
            }
        }
    }
}
