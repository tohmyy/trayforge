using System.IO;

namespace Trayforge.Shell;

internal static class TrayAssets
{
    public static string IconPath => Path.Combine(AppContext.BaseDirectory, "Assets", "trayforge.ico");
}
