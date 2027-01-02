# Trayforge

Trayforge is a Windows system-tray toolkit. One tray icon stays running, and you turn on only the modules you want. A module that is off is not created, and it does not run.

Settings live in a JSON file on your machine, at `%APPDATA%\Trayforge\settings.json`. Trayforge does not send telemetry and it does not need an account.

The idea of a single icon that hosts optional modules was inspired by modular menu-bar utilities such as [Vorssaint](https://github.com/vorssaintapp/vorssaint-utils). Trayforge is an original Windows application. It does not use that project's code, names, or branding.

## Modules

| Module | Status |
| --- | --- |
| Keep Awake | Included. Off until you enable it. |
| Clipboard history | Included. Off until you enable it. |
| Paste as plain text | Included. Off until you enable it. |
| Text snippets | Included. Off until you enable it. |
| URL cleaner | Included. Off until you enable it. |
| Color picker | Included. Off until you enable it. |
| Screenshot | Included. Off until you enable it. |
| File shelf | Included. Off until you enable it. |
| Quick toggles | Included. Off until you enable it. |
| Per-app volume | Included. Off until you enable it. |
| Window layouts | Included. Off until you enable it. Save layout and Restore layout are on the tray menu. |
| Window snapping | Included. Off until you enable it. Default hotkeys: Ctrl+Alt+Left, Ctrl+Alt+Right, and Ctrl+Alt+1 through Ctrl+Alt+4. |
| System monitor | Included. Off until you enable it. The flyout keeps a few minutes of samples, and a tray notification can appear when CPU stays over a chosen percentage. |
| Mouse tweaks | Planned |
| Command bar | Planned |
| App cleaner | Planned |

The ordered backlog, including installer, updates, and localization, is in [docs/ROADMAP.md](docs/ROADMAP.md).

## Why WPF

The shell is a .NET 8 WPF application. WPF provides the settings window, and the Windows Forms notify icon provides the tray icon, without a dependency on the Windows App SDK. WinUI 3 would pull packaging and bootstrap into the first build, before Trayforge has an installer.

`Trayforge.Core` and the modules target `net8.0`. The registry, settings store, and module tests run on any operating system. `Trayforge.App` targets `net8.0-windows` and is built on `windows-latest` in CI.

## How it fits together

- **Trayforge.Core** defines `ITrayModule`, `IModuleFactory`, the registry, and the host. The host calls `Create` only for modules that are enabled. If a module fails to start or stop, the host records the fault, leaves that module unloaded, and keeps running the others.
- **Settings** are a versioned JSON document. `SettingsService` loads, saves, and migrates older documents. Saves replace the file atomically.
- **Trayforge.App** is the tray icon and the settings window. Changes apply immediately. Closing the window leaves the icon running. A second process does not start another copy; it asks the running instance to open settings. Start with Windows is off until you turn it on; that checkbox registers or removes a per-user Run value. A module that failed shows a short fault in the tray menu. Settings offers Retry, which starts that module again and leaves the others as they are. The settings window lists recent module activity for this session (starts, stops, settings changes, and errors), newest first. That list stays in memory.
- **Trayforge.Modules.KeepAwake** calls `SetThreadExecutionState` while it is on. The request ends when you turn the module off or quit Trayforge. Its setting, "Keep the display on", is off by default, so the screen can still sleep.
- **Trayforge.Modules.ClipboardHistory** records plain text you copy while it is on. Entries are stored in the module folder and shown in a small window. Choose an entry to copy it again. The window's search box filters the list as you type. Up and down move the highlight, and Enter copies it. Pictures and other non-text data are ignored, and the same text is not recorded twice in a row. The module's settings set a maximum number of entries (the oldest are dropped past that), a pause switch, and a clear action that asks before it removes the saved list. The window opens when you turn the module on. If you close it, right-click the tray icon and choose Show clipboard history.
- **Trayforge.Modules.PastePlainText** adds Paste as plain text to the tray menu while the module is on. The command puts the clipboard back as Unicode text, dropping formatting such as RTF and HTML, and pastes it into the foreground window. If the clipboard has no text, it does nothing.
- **Trayforge.Modules.TextSnippets** keeps named bits of text on this machine. Add, edit, delete, and copy them in the settings window. Copy puts that snippet's text on the clipboard. The list is stored as JSON in the module folder, and it stays there when the module is off. While the module is on, an expansion prefix (blank, so off, until you set one) replaces a typed token such as `;addr` with that snippet.
- **Trayforge.Modules.UrlCleaner** watches the clipboard while it is on. A copied http or https link is put back without the tracking parameters `utm_source`, `utm_medium`, `utm_campaign`, `utm_term`, `utm_content`, `gclid`, and `fbclid`. Settings can name extra parameters to strip, and parameters to always keep. A kept parameter stays even when it is in that built-in list. The rest of the link, including the part after `#`, stays. Other clipboard text is left as it is. The settings window shows the last link this module cleaned.
- **Trayforge.Modules.ColorPicker** adds Pick a color to the tray menu while the module is on. Click a pixel to copy its color, or press Esc to cancel. Settings chooses hex, RGB, or HSL, and remembers the last format used. The last few colors are stored in the module folder, and Settings can copy one of them again.
- **Trayforge.Modules.Screenshot** adds Capture full screen and Capture region to the tray menu while the module is on. Full screen copies the virtual screen. Region asks you to drag a rectangle, or press Esc to cancel. Each capture is saved as a PNG under `Pictures\Trayforge`, then an annotation window opens with pen, arrow, rectangle, and text tools. Save writes the annotated image over that file. Copy puts the annotated image on the clipboard. Until you save, the file on disk is still the unannotated capture.
- **Trayforge.Modules.FileShelf** keeps files and folders you drop onto a window. Drag an entry back out to use it again, or drag it onto another row to reorder the list. Pin an entry to keep it, remove one, or drop unpinned paths whose files are gone. Paths are stored as JSON in the module folder. A path whose file is gone stays listed until you remove it or run that cleanup. The window opens when you turn the module on. If you close it, right-click the tray icon and choose Show file shelf.
- **Trayforge.Modules.QuickToggles** adds App theme and System theme to the tray menu while the module is on. Each item shows whether that setting currently uses the light theme or the dark theme, and choosing it switches the setting. Settings can hide either item. Hiding a toggle leaves the registry as it is. A missing `AppsUseLightTheme` or `SystemUsesLightTheme` value is treated as light.
- **Trayforge.Modules.VolumeMixer** lists current audio sessions while the module is on. Each row shows the process name, a mute button, and a volume slider. Volume and mute are remembered per process name in the module folder and reapplied when a matching session appears. The window opens when you turn the module on. If you close it, right-click the tray icon and choose Show per-app volume.
- **Trayforge.Modules.WindowLayouts** adds Save layout… and Restore layout… to the tray menu while the module is on. Save asks for a name, then records the bounds and process name of each visible top-level window in the module folder. A minimized window is stored and marked minimized. Restore asks which saved layout to apply, then moves windows whose process name matches. A saved window whose process is not running is skipped, and Trayforge reports how many were skipped.
- **Trayforge.Modules.WindowSnapping** moves the foreground window to a half or a quarter of the monitor that window is on. The snap uses that monitor's work area, so the taskbar stays visible. Default hotkeys: Ctrl+Alt+Left for the left half, Ctrl+Alt+Right for the right half, Ctrl+Alt+1 for the top-left quarter, Ctrl+Alt+2 for the top-right quarter, Ctrl+Alt+3 for the bottom-left quarter, and Ctrl+Alt+4 for the bottom-right quarter. The same snaps are on the tray menu while the module is on.
- **Trayforge.Modules.SystemMonitor** samples CPU and memory a few times a second while it is on. The tray tooltip shows the latest reading, and a small flyout shows the same numbers with sparklines of the last few minutes. Settings set the CPU percentage and how long CPU must stay over that line. When it does, Trayforge shows one tray notification and does not repeat it until CPU drops back under the line. The window opens when you turn the module on. If you close it, right-click the tray icon and choose Show system monitor. Turning the module off stops sampling and restores the usual tooltip.

Built-in modules are compiled into the application. "Not loaded" means Trayforge does not create the module object and does not start its work. Loading optional assemblies only when their module is enabled is a later roadmap item.

## Requirements

- Windows 10 or Windows 11 to run the app
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

## Build and run

```bash
dotnet restore Trayforge.sln
dotnet build Trayforge.sln
dotnet test Trayforge.sln
dotnet run --project src/Trayforge.App
```

The first launch creates the settings file and opens the settings window. Later launches stay in the tray. Left-click the icon to open settings. Right-click it for the module list and Quit. Starting Trayforge again while it is already running opens that instance's settings window.

`EnableWindowsTargeting` is on, so this project can compile on other operating systems. The app still runs only on Windows.

Core tests do not need Windows:

```bash
dotnet test tests/Trayforge.Core.Tests/Trayforge.Core.Tests.csproj
```

CI runs restore, build, and test on `windows-latest` for pull requests and for pushes to `main`.

## Settings file

```json
{
  "schemaVersion": 3,
  "lastSelectedModuleId": "keep-awake",
  "startWithWindows": false,
  "modules": {
    "keep-awake": {
      "enabled": true,
      "settings": {
        "keepDisplayOn": false
      }
    }
  }
}
```

A document written by an older build is migrated on load. A document from a newer build is left untouched and reported as an error, so an old Trayforge does not rewrite settings it does not understand.

The settings window can export this document to a JSON file, or import one. Import asks before it replaces the current settings. A corrupt file, or a file from a newer Trayforge, is refused, and both the running settings and the file on disk stay as they were.

The window remembers the module you had selected (`lastSelectedModuleId`) and selects it again the next time it opens. If that module is missing, it selects the first one. Open folder opens the Trayforge settings folder in File Explorer with `settings.json` selected.

Start with Windows is off until you turn it on in the settings window. When it is on, Trayforge registers a per-user Run value so it opens when you sign in. Turning it off removes that value. The choice is stored as `startWithWindows`.

Module files that are not settings, such as clipboard history, belong under `%APPDATA%\Trayforge\modules\<module-id>\`. That folder is created when the module asks for it. Clipboard history writes `history.json` there. Text snippets write `snippets.json` there. URL cleaner writes `last-cleaned.json` there when it rewrites a link. Color picker writes `recent.json` there, including the last copy format. Screenshot writes PNG files under `Pictures\Trayforge`. File shelf writes `shelf.json` there. Per-app volume writes `volumes.json` there. Window layouts write `layouts.json` there.

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md).

## License

Released under the [MIT license](LICENSE). Copyright (c) 2026 Oluwatofunmi Adeyinka.
