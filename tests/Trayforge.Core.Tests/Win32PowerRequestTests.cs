using Trayforge.Modules.KeepAwake;

namespace Trayforge.Core.Tests;

public class Win32PowerRequestTests
{
    [Fact]
    public void Set_matches_the_current_platform()
    {
        var power = new Win32PowerRequest();
        if (OperatingSystem.IsWindows())
        {
            power.Apply(AwakeRequirements.System);
            power.Release();
            return;
        }

        Assert.Throws<PlatformNotSupportedException>(() => power.Apply(AwakeRequirements.System));
        power.Release();
    }
}
