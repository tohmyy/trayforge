namespace Trayforge.Core.Modules;

/// <summary>
/// Shared enable, disable, and dispose behavior. <see cref="OnEnable"/> runs at most once
/// per instance; <see cref="Disable"/> is safe to call more than once.
/// </summary>
public abstract class TrayModuleBase : ITrayModule
{
    private bool _disposed;

    protected TrayModuleBase(string id, string name, string description)
    {
        ModuleIds.ThrowIfInvalid(id);
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("A module needs a name.", nameof(name));
        }

        if (string.IsNullOrWhiteSpace(description))
        {
            throw new ArgumentException("A module needs a description.", nameof(description));
        }

        Id = id;
        Name = name;
        Description = description;
    }

    public string Id { get; }

    public string Name { get; }

    public string Description { get; }

    public bool IsActive { get; private set; }

    protected IModuleContext? Context { get; private set; }

    public void Enable(IModuleContext context)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(context);
        if (IsActive)
        {
            return;
        }

        Context = context;
        try
        {
            OnEnable(context);
            IsActive = true;
        }
        catch
        {
            Context = null;
            throw;
        }
    }

    public void Disable()
    {
        if (!IsActive)
        {
            return;
        }

        try
        {
            OnDisable();
        }
        finally
        {
            IsActive = false;
            Context = null;
        }
    }

    public void OnSettingsChanged()
    {
        if (_disposed || !IsActive || Context is null)
        {
            return;
        }

        OnSettingsUpdated(Context);
    }

    public virtual bool TryRunAction(string key) => false;

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (_disposed)
        {
            return;
        }

        if (disposing)
        {
            Disable();
        }

        _disposed = true;
    }

    protected abstract void OnEnable(IModuleContext context);

    protected abstract void OnDisable();

    protected virtual void OnSettingsUpdated(IModuleContext context)
    {
    }
}
