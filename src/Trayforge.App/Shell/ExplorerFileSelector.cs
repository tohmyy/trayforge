using System.Diagnostics;
using System.IO;
using Trayforge.Core.Shell;

namespace Trayforge.Shell;

/// <summary>
/// Opens a folder in File Explorer with one file selected, via <c>explorer.exe /select</c>.
/// </summary>
internal sealed class ExplorerFileSelector : IFileExplorer
{
    public void OpenFolderWithFileSelected(string folderPath, string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folderPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("File Explorer is only available on Windows.");
        }

        var folder = Path.GetFullPath(folderPath);
        var file = Path.GetFullPath(filePath);
        var parent = Path.GetDirectoryName(file);
        if (!string.Equals(parent, folder, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("The file to select is not in the folder being opened.", nameof(filePath));
        }

        // /select opens the folder and highlights the file. Explorer hands the request
        // to the shell and returns immediately, including when a window is already open.
        using var process = Process.Start(new ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = "/select,\"" + file + "\"",
            UseShellExecute = true
        });
    }
}
