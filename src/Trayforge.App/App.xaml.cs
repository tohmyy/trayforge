using System.IO;
using System.Security;
using System.Windows;
using System.Windows.Threading;
using Trayforge.Core;
using Trayforge.Core.Modules;
using Trayforge.Core.Settings;
using Trayforge.Core.Shell;
using Trayforge.Modules.ClipboardHistory;
using Trayforge.Modules.ColorPicker;
using Trayforge.Modules.FileShelf;
using Trayforge.Modules.KeepAwake;
using Trayforge.Modules.PastePlainText;
using Trayforge.Modules.QuickToggles;
using Trayforge.Modules.Screenshot;
using Trayforge.Modules.SystemMonitor;
using Trayforge.Modules.TextSnippets;
using Trayforge.Modules.UrlCleaner;
using Trayforge.Modules.VolumeMixer;
using Trayforge.Modules.WindowLayouts;
using Trayforge.Modules.WindowSnapping;
using Trayforge.Shell;

namespace Trayforge;

// The process releases the tray, host, signal, and mutex from OnExit. WPF owns this Application instance.
#pragma warning disable CA1001
public partial class App : Application
{
    private Mutex? _instanceMutex;
    private bool _mutexOwned;
    private InstanceLaunch? _launch;
    private TrayIconController? _tray;
    private ActivityLog? _activity;
    private ModuleHost? _host;
    private ModuleController? _modules;
    private SettingsService? _settings;
    private WindowsStartup? _startup;
    private SettingsWindow? _settingsWindow;
    private ClipboardHistoryView? _clipboardHistory;
    private FileShelfView? _fileShelf;
    private PastePlainTextCommands? _pasteCommands;
    private TextSnippetStore? _snippets;
    private UrlCleanerPreviewStore? _urlPreview;
    private ColorPickerStore? _recentColors;
    private ColorPickerCommands? _colorCommands;
    private ScreenshotCommands? _screenshotCommands;
    private QuickTogglesCommands? _quickToggles;
    private VolumeMixerView? _volumeMixer;
    private WindowLayoutsCommands? _windowLayoutCommands;
    private WindowSnappingCommands? _windowSnappingCommands;
    private Win32ForegroundWindow? _snapForeground;
    private Win32PasteKeystroke? _pasteKeystroke;
    private SystemMonitorView? _systemMonitor;
    private PeriodicSampleTimer? _sampleTimer;
    private bool _exiting;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        DispatcherUnhandledException += OnDispatcherUnhandledException;

        var launch = new InstanceLaunch(() => new SessionEventSignal());
        _launch = launch;
        if (!launch.Claim(TryAcquireInstance))
        {
            launch.Dispose();
            _launch = null;
            Shutdown();
            return;
        }

        var settingsPath = TrayforgePaths.SettingsFile();
        var store = new JsonSettingsStore(settingsPath);
        var settings = new SettingsService(store);
        var firstRun = !store.Exists;
        var settingsReadable = true;

        try
        {
            settings.Load();
        }
        catch (SettingsException ex)
        {
            // Leave the Run key alone. Defaults would remove a startup entry the unreadable file still asks for.
            settingsReadable = false;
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
        _startup = new WindowsStartup(settings, new CurrentUserRunKey(), ProgramPath());
        if (settingsReadable)
        {
            try
            {
                _startup.ApplySavedSetting();
            }
            catch (Exception ex) when (IsStartupFailure(ex))
            {
                MessageBox.Show(
                    "Trayforge couldn't update the startup entry."
                    + Environment.NewLine + Environment.NewLine
                    + ex.Message,
                    "Trayforge",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }

        var registry = new ModuleRegistry();
        var clipboardHistory = new ClipboardHistoryView();
        _clipboardHistory = clipboardHistory;
        registry.Register(new KeepAwakeModuleFactory(new Win32PowerRequest()));
        registry.Register(new ClipboardHistoryModuleFactory(
            new Win32Clipboard(),
            new Win32ClipboardChangeSource(),
            clipboardHistory));
        var pasteKeystroke = new Win32PasteKeystroke();
        _pasteKeystroke = pasteKeystroke;
        var pasteCommands = new PastePlainTextCommands(new Win32PlainTextClipboard(), pasteKeystroke);
        _pasteCommands = pasteCommands;
        registry.Register(new PastePlainTextModuleFactory(pasteCommands));
        var snippets = TextSnippetStore.Load(
            Path.Combine(TrayforgePaths.ModuleStorageRoot(), TextSnippetsModule.ModuleId),
            new SnippetClipboard());
        _snippets = snippets;
        registry.Register(new TextSnippetsModuleFactory(snippets, new Win32KeyboardHook()));
        var urlPreview = UrlCleanerPreviewStore.Load(
            Path.Combine(TrayforgePaths.ModuleStorageRoot(), UrlCleanerModule.ModuleId));
        _urlPreview = urlPreview;
        registry.Register(new UrlCleanerModuleFactory(
            new Win32UrlCleanerClipboard(),
            new Win32UrlCleanerChangeSource(),
            urlPreview));
        var colorClipboard = new Win32ColorPickerClipboard();
        var recentColors = ColorPickerStore.Load(
            Path.Combine(TrayforgePaths.ModuleStorageRoot(), ColorPickerModule.ModuleId),
            colorClipboard);
        _recentColors = recentColors;
        var colorCommands = new ColorPickerCommands(
            new ColorEyedropper(),
            new Win32ScreenPixelReader(),
            colorClipboard,
            recentColors);
        _colorCommands = colorCommands;
        registry.Register(new ColorPickerModuleFactory(colorCommands, recentColors));
        var screenshotCommands = new ScreenshotCommands(
            new ScreenshotCapture(
                new Win32ScreenBounds(),
                new Win32ScreenCapture(),
                new ScreenshotRegionPicker(),
                new PngBitmapWriter(),
                new ScreenshotAnnotator(),
                new Win32ImageClipboard(),
                ScreenshotPaths.OutputDirectory()));
        _screenshotCommands = screenshotCommands;
        registry.Register(new ScreenshotModuleFactory(screenshotCommands));
        var fileShelf = FileShelfStore.Load(
            Path.Combine(TrayforgePaths.ModuleStorageRoot(), FileShelfModule.ModuleId));
        var fileShelfView = new FileShelfView();
        _fileShelf = fileShelfView;
        registry.Register(new FileShelfModuleFactory(fileShelf, fileShelfView));
        var quickToggles = new QuickTogglesCommands(new Win32ThemeRegistry());
        _quickToggles = quickToggles;
        registry.Register(new QuickTogglesModuleFactory(quickToggles));
        var volumeMixerView = new VolumeMixerView();
        _volumeMixer = volumeMixerView;
        registry.Register(new VolumeMixerModuleFactory(new CoreAudioSessionCatalog(), volumeMixerView));
        var windowLayouts = WindowLayoutStore.Load(
            Path.Combine(TrayforgePaths.ModuleStorageRoot(), WindowLayoutsModule.ModuleId));
        var windowLayoutCommands = new WindowLayoutsCommands(
            new Win32WindowEnumerator(),
            new Win32WindowMover(),
            new LayoutNamePrompt(),
            new LayoutRestorePrompt(),
            windowLayouts);
        _windowLayoutCommands = windowLayoutCommands;
        registry.Register(new WindowLayoutsModuleFactory(windowLayoutCommands, windowLayouts));
        var snapForeground = new Win32ForegroundWindow();
        _snapForeground = snapForeground;
        var windowSnappingCommands = new WindowSnappingCommands(
            new WindowSnapService(
                snapForeground,
                new Win32MonitorBounds(),
                new Win32SnapWindowMover()));
        _windowSnappingCommands = windowSnappingCommands;
        registry.Register(new WindowSnappingModuleFactory(windowSnappingCommands, new Win32SnapHotkeys()));
        var trayTooltip = new TrayTooltip();
        var trayNotification = new TrayNotification();
        var sampleTimer = new PeriodicSampleTimer(SystemMonitorModule.SampleInterval);
        _sampleTimer = sampleTimer;
        var systemMonitorView = new SystemMonitorView();
        _systemMonitor = systemMonitorView;
        registry.Register(new SystemMonitorModuleFactory(
            new Win32SystemSampler(),
            sampleTimer,
            trayTooltip,
            trayNotification,
            new SystemMonitorClock(),
            systemMonitorView));

        _activity = new ActivityLog(inner: new TraceModuleLog());
        _host = new ModuleHost(registry, settings, _activity, TrayforgePaths.ModuleStorageRoot());
        _host.Apply();
        _modules = new ModuleController(_host, settings);

        _tray = new TrayIconController(
            ShowSettings,
            ToggleFromTray,
            Quit,
            () => _modules.GetSnapshots(),
            TrayCommands,
            RememberForegroundWindows);
        _tray.Show();
        trayTooltip.Attach(_tray);
        trayNotification.Attach(_tray);
        _modules.Changed += (_, _) => _tray.Refresh();
        launch.WhenSignaled(ShowSettingsFromAnyThread);

        if (firstRun)
        {
            ShowSettings();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _exiting = true;
        _launch?.Dispose();
        _launch = null;
        _tray?.Dispose();
        _tray = null;
        _host?.Dispose();
        _host = null;
        _sampleTimer?.Dispose();
        _sampleTimer = null;
        ReleaseMutex();
        base.OnExit(e);
    }

    private TrayCommand[] TrayCommands()
    {
        var commands = new List<TrayCommand>();
        if (_clipboardHistory is { CanOpen: true })
        {
            commands.Add(new TrayCommand("Show clipboard history", _clipboardHistory.Open));
        }

        if (_fileShelf is { CanOpen: true })
        {
            commands.Add(new TrayCommand("Show file shelf", _fileShelf.Open));
        }

        if (_volumeMixer is { CanOpen: true })
        {
            commands.Add(new TrayCommand("Show per-app volume", _volumeMixer.Open));
        }

        if (_systemMonitor is { CanOpen: true })
        {
            commands.Add(new TrayCommand("Show system monitor", _systemMonitor.Open));
        }

        if (_pasteCommands is { IsAvailable: true })
        {
            commands.Add(new TrayCommand("Paste as plain text", PasteAsPlainText));
        }

        if (_colorCommands is { IsAvailable: true })
        {
            commands.Add(new TrayCommand("Pick a color", PickColor));
        }

        if (_screenshotCommands is { IsAvailable: true })
        {
            commands.Add(new TrayCommand("Capture full screen", CaptureFullScreen));
            commands.Add(new TrayCommand("Capture region", CaptureRegion));
        }

        if (_windowLayoutCommands is { IsAvailable: true })
        {
            commands.Add(new TrayCommand("Save layout…", SaveWindowLayout));
            commands.Add(new TrayCommand("Restore layout…", RestoreWindowLayout));
        }

        if (_windowSnappingCommands is { IsAvailable: true })
        {
            foreach (var target in SnapHotkeys.All)
            {
                var snapTarget = target;
                commands.Add(new TrayCommand(SnapHotkeys.TrayLabel(snapTarget), () => SnapForegroundWindow(snapTarget)));
            }
        }

        if (_quickToggles is not null)
        {
            foreach (var item in _quickToggles.MenuItems)
            {
                if (string.Equals(item.Id, QuickTogglesMenu.AppThemeId, StringComparison.Ordinal))
                {
                    commands.Add(new TrayCommand(item.Label, ToggleAppTheme));
                }
                else if (string.Equals(item.Id, QuickTogglesMenu.SystemThemeId, StringComparison.Ordinal))
                {
                    commands.Add(new TrayCommand(item.Label, ToggleSystemTheme));
                }
            }
        }

        return commands.ToArray();
    }

    private void PasteAsPlainText()
    {
        if (_pasteCommands is not { IsAvailable: true })
        {
            return;
        }

        try
        {
            _pasteCommands.Paste();
        }
        catch (Exception ex) when (IsPasteFailure(ex))
        {
            MessageBox.Show(ex.Message, "Trayforge", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void PickColor()
    {
        if (_colorCommands is not { IsAvailable: true })
        {
            return;
        }

        try
        {
            _colorCommands.Pick();
        }
        catch (Exception ex) when (IsPickFailure(ex))
        {
            MessageBox.Show(ex.Message, "Trayforge", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void CaptureFullScreen()
    {
        if (_screenshotCommands is not { IsAvailable: true })
        {
            return;
        }

        try
        {
            _screenshotCommands.CaptureFullScreen();
        }
        catch (Exception ex) when (IsScreenshotFailure(ex))
        {
            MessageBox.Show(ex.Message, "Trayforge", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ToggleAppTheme()
    {
        if (_quickToggles is not { IsAvailable: true })
        {
            return;
        }

        try
        {
            _quickToggles.ToggleAppTheme();
        }
        catch (Exception ex) when (IsThemeFailure(ex))
        {
            MessageBox.Show(ex.Message, "Trayforge", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ToggleSystemTheme()
    {
        if (_quickToggles is not { IsAvailable: true })
        {
            return;
        }

        try
        {
            _quickToggles.ToggleSystemTheme();
        }
        catch (Exception ex) when (IsThemeFailure(ex))
        {
            MessageBox.Show(ex.Message, "Trayforge", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void SaveWindowLayout()
    {
        if (_windowLayoutCommands is not { IsAvailable: true })
        {
            return;
        }

        try
        {
            _windowLayoutCommands.SaveLayout();
        }
        catch (Exception ex) when (IsLayoutFailure(ex))
        {
            MessageBox.Show(ex.Message, "Trayforge", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void RestoreWindowLayout()
    {
        if (_windowLayoutCommands is not { IsAvailable: true })
        {
            return;
        }

        try
        {
            var result = _windowLayoutCommands.RestoreLayout();
            if (result is not null)
            {
                MessageBox.Show(result.Report, "Trayforge", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        catch (Exception ex) when (IsLayoutFailure(ex))
        {
            MessageBox.Show(ex.Message, "Trayforge", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void RememberForegroundWindows()
    {
        _pasteKeystroke?.RememberForeground();
        _snapForeground?.RememberForeground();
    }

    private void SnapForegroundWindow(SnapTarget target)
    {
        if (_windowSnappingCommands is not { IsAvailable: true })
        {
            return;
        }

        try
        {
            _windowSnappingCommands.Snap(target);
        }
        catch (Exception ex) when (IsSnapFailure(ex))
        {
            MessageBox.Show(ex.Message, "Trayforge", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void CaptureRegion()
    {
        if (_screenshotCommands is not { IsAvailable: true })
        {
            return;
        }

        try
        {
            _screenshotCommands.CaptureRegion();
        }
        catch (Exception ex) when (IsScreenshotFailure(ex))
        {
            MessageBox.Show(ex.Message, "Trayforge", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private static bool IsPasteFailure(Exception exception)
        => exception is ArgumentException
            or InvalidOperationException
            or PlatformNotSupportedException;

    private static bool IsPickFailure(Exception exception)
        => exception is ArgumentException
            or InvalidOperationException
            or IOException
            or PlatformNotSupportedException
            or UnauthorizedAccessException;

    private static bool IsScreenshotFailure(Exception exception)
        => exception is ArgumentException
            or InvalidOperationException
            or IOException
            or PlatformNotSupportedException
            or UnauthorizedAccessException;

    private static bool IsLayoutFailure(Exception exception)
        => exception is ArgumentException
            or InvalidOperationException
            or IOException
            or PlatformNotSupportedException
            or UnauthorizedAccessException;

    private static bool IsSnapFailure(Exception exception)
        => exception is ArgumentException
            or InvalidOperationException
            or PlatformNotSupportedException;

    private static bool IsThemeFailure(Exception exception)
        => exception is ArgumentException
            or InvalidOperationException
            or IOException
            or PlatformNotSupportedException
            or UnauthorizedAccessException
            or System.Security.SecurityException;

    private void ShowSettingsFromAnyThread()
    {
        if (_exiting)
        {
            return;
        }

        if (Dispatcher.CheckAccess())
        {
            ShowSettings();
            return;
        }

        try
        {
            Dispatcher.BeginInvoke(new Action(ShowSettings));
        }
        catch (InvalidOperationException)
        {
            // The dispatcher is already shutting down.
        }
    }

    private void ShowSettings()
    {
        if (_exiting || _modules is null || _settings is null || _startup is null || _activity is null || _snippets is null || _urlPreview is null || _recentColors is null)
        {
            return;
        }

        if (_settingsWindow is not null)
        {
            BringToFront(_settingsWindow);
            return;
        }

        _settingsWindow = new SettingsWindow(_modules, _settings, Quit, new ExplorerFileSelector(), _startup, _activity, _snippets, _urlPreview, _recentColors);
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
        BringToFront(_settingsWindow);
    }

    private static void BringToFront(Window window)
    {
        if (window.WindowState == WindowState.Minimized)
        {
            window.WindowState = WindowState.Normal;
        }

        // Toggling Topmost asks Windows to show the window when Activate is ignored,
        // including after a second launch signals this instance. Topmost is not left on.
        window.Activate();
        window.Topmost = true;
        window.Topmost = false;
        window.Focus();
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

    private static string ProgramPath()
    {
        var path = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new InvalidOperationException("Trayforge couldn't find its own program path.");
        }

        return path;
    }

    private static bool IsStartupFailure(Exception exception)
        => exception is ArgumentException
            or InvalidOperationException
            or IOException
            or PlatformNotSupportedException
            or UnauthorizedAccessException
            or SecurityException;

    private bool TryAcquireInstance()
    {
        // Local\ is the logon session, so another session can run its own Trayforge.
        // SessionEventSignal uses the same scope for the show-settings event.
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
