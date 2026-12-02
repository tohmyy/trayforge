using Trayforge.Core;

namespace Trayforge.Core.Tests;

public class TrayforgePathsTests
{
    [Fact]
    public void Combines_the_app_folder_under_the_given_root()
    {
        var root = Path.Combine("C:", "Users", "ada", "AppData", "Roaming");

        Assert.Equal(
            Path.Combine(root, "Trayforge", "settings.json"),
            TrayforgePaths.SettingsFile(root));
        Assert.Equal(
            Path.Combine(root, "Trayforge", "modules"),
            TrayforgePaths.ModuleStorageRoot(root));
    }

    [Fact]
    public void Default_settings_file_uses_the_os_application_data_folder()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrWhiteSpace(appData))
        {
            Assert.Throws<InvalidOperationException>(() => TrayforgePaths.SettingsFile());
            return;
        }

        Assert.Equal(Path.Combine(appData, "Trayforge", "settings.json"), TrayforgePaths.SettingsFile());
    }
}
