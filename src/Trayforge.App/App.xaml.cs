using System.Windows;
using System.Windows.Threading;
using Trayforge.Core;
using Trayforge.Core.Modules;
using Trayforge.Core.Settings;
using Trayforge.Modules.KeepAwake;
using Trayforge.Shell;

namespace Trayforge;

// The process releases the tray, host, and mutex from OnExit. WPF owns this Application instance.
#pragma warning disable CA1001
public partial class App : Application
{
    private Mutex? _instanceMutex;
    private bool _mutexOwned;
    private TrayIconController? _tray;
    private ModuleHost? _host;
    private ModuleController? _modules;
    private SettingsService? _settings;
    private SettingsWindow? _settingsWindow;
    private bool _exiting;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        DispatcherUnhandledException += OnDispatcherUnhandledException;

        if (!TryAcquireInstance())
        {
            MessageBox.Show(
                "Trayforge is already running. Look for the tray icon.",
                "Trayforge",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            Shutdown();
            return;
        }

        var settingsPath = TrayforgePaths.SettingsFile();
        var store = new JsonSettingsStore(settingsPath);
        var settings = new SettingsService(store);
        var firstRun = !store.Exists;

        try
        {
            settings.Load();
        }
        catch (SettingsException ex)
        {
            MessageBox.Show(
                "Trayforge couldn't read settings."
                + Environment.NewLine + Environment.NewLine
                + settingsPath
                + Environment.NewLine + Environment.NewLine
                + ex.Message
                + Environment.NewLine + Environment.NewLine
                + "The file was left unchanged. Trayforge is using defaults until that file is replaced.",
                "Trayforge",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            settings = new SettingsService(new SuspendedSettingsStore(settingsPath));
            settings.Load();
            firstRun = false;
        }

        if (firstRun)
        {
            try
            {
                settings.Save();
            }
            catch (SettingsException ex)
            {
                MessageBox.Show(
                    "Trayforge couldn't create the settings file." + Environment.NewLine + Environment.NewLine + ex.Message,
                    "Trayforge",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }

        _settings = settings;
        var registry = new ModuleRegistry();
        registry.Register(new KeepAwakeModuleFactory(new Win32PowerRequest()));

        _host = new ModuleHost(registry, settings, new TraceModuleLog(), TrayforgePaths.ModuleStorageRoot());
        _host.Apply();
        _modules = new ModuleController(_host, settings);

        _tray = new TrayIconController(ShowSettings, ToggleFromTray, Quit, () => _modules.GetSnapshots());
        _tray.Show();
        _modules.Changed += (_, _) => _tray.Refresh();

        if (firstRun)
        {
            ShowSettings();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        _tray = null;
        _host?.Dispose();
        _host = null;
        ReleaseMutex();
        base.OnExit(e);
    }

    private void ShowSettings()
    {
        if (_modules is null || _settings is null)
        {
            return;
        }

        if (_settingsWindow is not null)
        {
            if (_settingsWindow.WindowState == WindowState.Minimized)
            {
                _settingsWindow.WindowState = WindowState.Normal;
            }

            _settingsWindow.Activate();
            return;
        }

        _settingsWindow = new SettingsWindow(_modules, _settings, Quit, new ExplorerFileSelector());
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }

    private void ToggleFromTray(string moduleId)
    {
        if (_modules is null || _settings is null)
        {
            return;
        }

        try
        {
            _modules.SetEnabled(moduleId, !_settings.IsModuleEnabled(moduleId));
        }
        catch (SettingsException ex)
        {
            MessageBox.Show(ex.Message, "Trayforge", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Quit()
    {
        if (_exiting)
        {
            return;
        }

        _exiting = true;
        _settingsWindow?.Close();
        Shutdown();
    }

    private bool TryAcquireInstance()
    {
        _instanceMutex = new Mutex(false, @"Local\Trayforge");
        try
        {
            _mutexOwned = _instanceMutex.WaitOne(TimeSpan.Zero);
        }
        catch (AbandonedMutexException)
        {
            _mutexOwned = true;
        }

        if (_mutexOwned)
        {
            return true;
        }

        _instanceMutex.Dispose();
        _instanceMutex = null;
        return false;
    }

    private void ReleaseMutex()
    {
        if (_instanceMutex is null)
        {
            return;
        }

        if (_mutexOwned)
        {
            try
            {
                _instanceMutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
                // The mutex was already released or was not owned.
            }
        }

        _instanceMutex.Dispose();
        _instanceMutex = null;
        _mutexOwned = false;
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        try
        {
            MessageBox.Show(e.Exception.Message, "Trayforge", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        catch (InvalidOperationException)
        {
            // The dispatcher is already shutting down.
        }

        Quit();
    }
}
