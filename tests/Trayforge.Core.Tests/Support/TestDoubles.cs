using Trayforge.Core.Modules;
using Trayforge.Core.Settings;

namespace Trayforge.Core.Tests.Support;

internal sealed class MemorySettingsStore : ISettingsStore
{
    public string? Contents { get; set; }

    public int WriteCount { get; private set; }

    public bool Exists => Contents is not null;

    public string Location { get; set; } = "memory://settings.json";

    public string? Read() => Contents;

    public void Write(string contents)
    {
        Contents = contents;
        WriteCount++;
    }
}

internal static class SettingsFactory
{
    public static (SettingsService Service, MemorySettingsStore Store) Create(string? json = null)
    {
        var store = new MemorySettingsStore();
        if (json is not null)
        {
            store.Contents = json;
        }

        var service = new SettingsService(store);
        service.Load();
        return (service, store);
    }
}

internal sealed class ListModuleLog : IModuleLog
{
    public List<(string ModuleId, string Message)> Infos { get; } = new();

    public List<(string ModuleId, string Message, Exception? Exception)> Errors { get; } = new();

    public void Info(string moduleId, string message) => Infos.Add((moduleId, message));

    public void ReportError(string moduleId, string message, Exception? exception = null)
        => Errors.Add((moduleId, message, exception));
}

internal sealed class FakeModule : ITrayModule
{
    public FakeModule(string id, string name, string description)
    {
        Id = id;
        Name = name;
        Description = description;
    }

    public string Id { get; }

    public string Name { get; }

    public string Description { get; }

    public bool IsActive { get; private set; }

    public int EnableCalls { get; private set; }

    public int DisableCalls { get; private set; }

    public int SettingsChangedCalls { get; private set; }

    public int DisposeCalls { get; private set; }

    public bool ThrowOnEnable { get; set; }

    public bool ThrowOnDisable { get; set; }

    public IModuleContext? LastContext { get; private set; }

    public Action<IModuleContext>? DuringEnable { get; set; }

    public void Enable(IModuleContext context)
    {
        EnableCalls++;
        LastContext = context;
        DuringEnable?.Invoke(context);
        if (ThrowOnEnable)
        {
            throw new InvalidOperationException("enable failed");
        }

        IsActive = true;
    }

    public void Disable()
    {
        DisableCalls++;
        if (ThrowOnDisable)
        {
            throw new InvalidOperationException("disable failed");
        }

        IsActive = false;
    }

    public void OnSettingsChanged() => SettingsChangedCalls++;

    public void Dispose()
    {
        DisposeCalls++;
        if (IsActive && !ThrowOnDisable)
        {
            Disable();
        }
    }
}

internal sealed class FakeFactory : IModuleFactory
{
    private readonly Func<ITrayModule>? _create;

    public FakeFactory(
        string id,
        string name,
        string description,
        Func<ITrayModule>? create = null,
        ModuleSettingsSection? section = null)
    {
        Id = id;
        Name = name;
        Description = description;
        SettingsSection = section ?? ModuleSettingsSection.Empty;
        _create = create;
    }

    public int CreateCalls { get; private set; }

    public string Id { get; }

    public string Name { get; }

    public string Description { get; }

    public ModuleSettingsSection SettingsSection { get; }

    public ITrayModule Create()
    {
        CreateCalls++;
        return _create?.Invoke() ?? new FakeModule(Id, Name, Description);
    }
}

internal sealed class TempDirectory : IDisposable
{
    public TempDirectory()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "trayforge-tests", Guid.NewGuid().ToString("n"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public void Dispose()
    {
        if (Directory.Exists(Path))
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}

internal sealed class RecordingPowerRequest : Trayforge.Modules.KeepAwake.IPowerRequest
{
    public List<string> Calls { get; } = new();

    public Trayforge.Modules.KeepAwake.AwakeRequirements? LastRequest { get; private set; }

    public int ReleaseCount { get; private set; }

    public void Apply(Trayforge.Modules.KeepAwake.AwakeRequirements requirements)
    {
        LastRequest = requirements;
        Calls.Add("apply:" + requirements);
    }

    public void Release()
    {
        ReleaseCount++;
        LastRequest = null;
        Calls.Add("release");
    }
}
