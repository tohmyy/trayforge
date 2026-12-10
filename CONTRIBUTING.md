# Contributing to Trayforge

Thanks for helping Trayforge stay small, local, and predictable.

## Ground rules

- Keep the app local-first. Do not add telemetry, accounts, or network calls unless a roadmap item says so.
- A module runs only while it is enabled. `IModuleFactory.Create` is called when the module is turned on, and the instance is disposed when it is turned off.
- Settings stay in `%APPDATA%\Trayforge`. Put larger module data in the module storage directory from `IModuleContext`, not in `settings.json`.
- Prefer a small pull request that matches one unchecked item in [docs/ROADMAP.md](docs/ROADMAP.md). The next item is the first unchecked box.
- Do not copy code, names, or branding from other menu-bar or tray projects.

## Build

Install the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0). On Windows:

```bash
dotnet build Trayforge.sln
dotnet test Trayforge.sln
dotnet run --project src/Trayforge.App
```

The core test project targets `net8.0` and runs on Linux and macOS as well:

```bash
dotnet test tests/Trayforge.Core.Tests/Trayforge.Core.Tests.csproj
```

GitHub Actions runs restore, build, and test on `windows-latest`.

## Add a module

1. Create a class library targeting `net8.0` under `src/Modules/<Name>` and reference `Trayforge.Core`.
2. Implement `ITrayModule` (or subclass `TrayModuleBase`) and an `IModuleFactory`.
3. Use a kebab-case id, such as `clipboard-history`. Setting keys are camel case, such as `maxEntries`.
4. Describe the settings section on the factory. The settings window renders boolean, number, and string fields from that section, plus a button for each action. An action can carry a confirmation question. Disabled modules are not constructed, so the section has to be available from the factory.
5. Register the factory in `App.OnStartup` next to Keep Awake.
6. Add tests beside the existing ones. Test the module with a fake for any operating-system call, the way Keep Awake uses `IPowerRequest`.
7. Update the module table in `README.md` and check off the roadmap item the change completes.

A module reads settings through `IModuleContext.Settings`. The shell saves edits and then calls `OnSettingsChanged` if the module is running.

```csharp
public sealed class NotesModule : TrayModuleBase
{
    public NotesModule()
        : base("notes", "Notes", "Keeps a short note on this machine.")
    {
    }

    protected override void OnEnable(IModuleContext context)
    {
        context.Log.Info(Id, context.Settings.GetString(Id, "text") ?? "Notes started.");
    }

    protected override void OnDisable()
    {
    }
}
```

## Settings and migrations

The current schema version is `SettingsSchema.Current`. When the shape of `settings.json` changes, add an `ISettingsMigration` from the previous version to the next one, register it with `SettingsMigrator`, and bump `SettingsSchema.Current`. Migrations move one version at a time. Cover the old document, a document that is already current, and a document from a newer version with tests.

## Code style

The repository uses the SDK defaults plus `.editorconfig`: four spaces for C#, nullable reference types, and warnings treated as errors. Public host and settings types are the extension surface, so keep their names stable once a module ships against them.

## Pull requests

- Describe what changed and how you tested it.
- Keep the solution building and `dotnet test` passing.
- Leave unrelated files alone.
