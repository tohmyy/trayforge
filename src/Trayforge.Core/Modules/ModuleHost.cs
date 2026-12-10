namespace Trayforge.Core.Modules;

/// <summary>
/// Starts the modules that settings mark as enabled and leaves every other module unloaded.
/// A failed module is discarded and reported on its snapshot. The next <see cref="Apply"/>
/// tries every enabled module that is not loaded. <see cref="Retry"/> tries only the module
/// it is given. Start, stop, a settings change, and failures are written to <see cref="IModuleLog"/>.
/// Module code must not call back into the host.
/// </summary>
public sealed class ModuleHost : IDisposable
{
    private readonly object _gate = new();
    private readonly ISettingsReader _settings;
    private readonly IModuleLog _log;
    private readonly string _storageRoot;
    private readonly IReadOnlyList<IModuleFactory> _factories;
    private readonly Dictionary<string, IModuleFactory> _byId;
    private readonly Dictionary<string, ITrayModule> _running = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _faults = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyList<string> _unknown = Array.Empty<string>();
    private bool _disposed;

    public ModuleHost(ModuleRegistry registry, ISettingsReader settings, IModuleLog log, string storageRoot)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(log);
        if (string.IsNullOrWhiteSpace(storageRoot))
        {
            throw new ArgumentException("A module storage root is required.", nameof(storageRoot));
        }

        _settings = settings;
        _log = log;
        _storageRoot = storageRoot;
        _factories = registry.Factories;
        _byId = new Dictionary<string, IModuleFactory>(StringComparer.OrdinalIgnoreCase);
        foreach (var factory in _factories)
        {
            _byId.Add(factory.Id, factory);
        }
    }

    public IReadOnlyList<string> UnknownEnabledModules
    {
        get
        {
            lock (_gate)
            {
                return _unknown.ToArray();
            }
        }
    }

    public void Apply()
    {
        var enabled = new HashSet<string>(_settings.GetEnabledModuleIds(), StringComparer.OrdinalIgnoreCase);
        lock (_gate)
        {
            ThrowIfDisposed();
            ApplyUnlocked(enabled);
        }
    }

    /// <summary>
    /// Starts <paramref name="moduleId"/> again when it is enabled and not loaded.
    /// Modules that are off, unknown, or already running stay as they are, and no other
    /// module is started or stopped. A failure is stored on this module's snapshot.
    /// </summary>
    public void Retry(string moduleId)
    {
        ModuleIds.ThrowIfInvalid(moduleId);
        lock (_gate)
        {
            ThrowIfDisposed();
            if (!_byId.TryGetValue(moduleId, out var factory))
            {
                return;
            }

            if (!_settings.IsModuleEnabled(moduleId) || _running.ContainsKey(moduleId))
            {
                return;
            }

            StartUnlocked(factory);
        }
    }

    public void NotifySettingsChanged(string moduleId)
    {
        ModuleIds.ThrowIfInvalid(moduleId);
        ITrayModule? module;
        lock (_gate)
        {
            ThrowIfDisposed();
            _running.TryGetValue(moduleId, out module);
        }

        if (module is null)
        {
            return;
        }

        module.OnSettingsChanged();
        _log.Info(moduleId, "Module settings changed.");
    }

    /// <summary>
    /// Runs a settings-section action. A loaded module handles it. When the module is not loaded,
    /// the factory handles it so the action still works while the module is off.
    /// Returns false when the module or the action is unknown.
    /// </summary>
    public bool RunAction(string moduleId, string key)
    {
        ModuleIds.ThrowIfInvalid(moduleId);
        SettingKeys.ThrowIfInvalid(key);

        ITrayModule? module;
        IModuleFactory? factory;
        lock (_gate)
        {
            ThrowIfDisposed();
            _running.TryGetValue(moduleId, out module);
            _byId.TryGetValue(moduleId, out factory);
        }

        if (module is not null)
        {
            return module.TryRunAction(key);
        }

        if (factory is null)
        {
            return false;
        }

        var context = new ModuleContext(
            moduleId,
            _settings,
            _log,
            Path.Combine(_storageRoot, moduleId));
        return factory.TryRunAction(key, context);
    }

    public IReadOnlyList<ModuleSnapshot> GetSnapshots()
    {
        (IModuleFactory Factory, bool Loaded, bool Active, string? Fault)[] rows;
        lock (_gate)
        {
            ThrowIfDisposed();
            rows = new (IModuleFactory, bool, bool, string?)[_factories.Count];
            for (var index = 0; index < _factories.Count; index++)
            {
                var factory = _factories[index];
                _running.TryGetValue(factory.Id, out var module);
                _faults.TryGetValue(factory.Id, out var fault);
                rows[index] = (factory, module is not null, module?.IsActive == true, fault);
            }
        }

        var snapshots = new List<ModuleSnapshot>(rows.Length);
        foreach (var row in rows)
        {
            snapshots.Add(new ModuleSnapshot(
                row.Factory.Id,
                row.Factory.Name,
                row.Factory.Description,
                _settings.IsModuleEnabled(row.Factory.Id),
                row.Loaded,
                row.Active,
                row.Fault,
                row.Factory.SettingsSection));
        }

        return snapshots;
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            foreach (var id in _running.Keys.ToArray())
            {
                StopUnlocked(id);
            }
        }
    }

    private void ApplyUnlocked(HashSet<string> enabled)
    {
        var unknown = new List<string>();
        foreach (var id in enabled)
        {
            if (_byId.ContainsKey(id))
            {
                continue;
            }

            unknown.Add(id);
            _log.ReportError(id, "This module is enabled in settings but is not installed.");
        }

        _unknown = unknown;

        foreach (var factory in _factories)
        {
            var shouldRun = enabled.Contains(factory.Id);
            var isRunning = _running.ContainsKey(factory.Id);
            if (shouldRun && !isRunning)
            {
                StartUnlocked(factory);
            }
            else if (!shouldRun && isRunning)
            {
                StopUnlocked(factory.Id);
            }
        }
    }

    private void StartUnlocked(IModuleFactory factory)
    {
        ITrayModule module;
        try
        {
            module = factory.Create();
        }
        catch (Exception ex)
        {
            _faults[factory.Id] = ex.Message;
            _log.ReportError(factory.Id, "Module failed to load.", ex);
            return;
        }

        var context = new ModuleContext(
            factory.Id,
            _settings,
            _log,
            Path.Combine(_storageRoot, factory.Id));

        try
        {
            module.Enable(context);
            _running[factory.Id] = module;
            _faults.Remove(factory.Id);
            _log.Info(factory.Id, "Module started.");
        }
        catch (Exception ex)
        {
            _faults[factory.Id] = ex.Message;
            _log.ReportError(factory.Id, "Module failed to start.", ex);
            DisposeQuietly(factory.Id, module);
        }
    }

    private void StopUnlocked(string moduleId)
    {
        if (!_running.Remove(moduleId, out var module))
        {
            return;
        }

        _faults.Remove(moduleId);
        _log.Info(moduleId, "Module stopped.");
        try
        {
            if (module.IsActive)
            {
                module.Disable();
            }
        }
        catch (Exception ex)
        {
            _faults[moduleId] = ex.Message;
            _log.ReportError(moduleId, "Module failed while stopping.", ex);
        }

        DisposeQuietly(moduleId, module);
    }

    private void DisposeQuietly(string moduleId, ITrayModule module)
    {
        try
        {
            module.Dispose();
        }
        catch (Exception ex)
        {
            _log.ReportError(moduleId, "Module dispose failed.", ex);
        }
    }

    private void ThrowIfDisposed()
        => ObjectDisposedException.ThrowIf(_disposed, this);
}
