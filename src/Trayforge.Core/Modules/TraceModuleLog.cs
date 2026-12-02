using System.Diagnostics;

namespace Trayforge.Core.Modules;

public sealed class TraceModuleLog : IModuleLog
{
    public void Info(string moduleId, string message)
        => Trace.WriteLine($"[trayforge] {moduleId}: {message}");

    public void ReportError(string moduleId, string message, Exception? exception = null)
        => Trace.WriteLine($"[trayforge] {moduleId}: {message}{Format(exception)}");

    private static string Format(Exception? exception)
        => exception is null ? string.Empty : " " + exception.GetType().Name + ": " + exception.Message;
}
