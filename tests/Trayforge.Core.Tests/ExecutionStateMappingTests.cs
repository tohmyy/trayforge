using Trayforge.Modules.KeepAwake;

namespace Trayforge.Core.Tests;

public class ExecutionStateMappingTests
{
    [Theory]
    [InlineData(AwakeRequirements.None, 0x80000000u)]
    [InlineData(AwakeRequirements.System, 0x80000001u)]
    [InlineData(AwakeRequirements.Display, 0x80000002u)]
    [InlineData(AwakeRequirements.System | AwakeRequirements.Display, 0x80000003u)]
    public void Maps_each_flag_combination(AwakeRequirements requirements, uint expected)
    {
        Assert.Equal(expected, ExecutionStateMapping.ToNative(requirements));
    }

    [Fact]
    public void Clear_is_continuous_only()
    {
        Assert.Equal(0x80000000u, ExecutionStateMapping.Continuous);
        Assert.Equal(0x00000001u, ExecutionStateMapping.SystemRequired);
        Assert.Equal(0x00000002u, ExecutionStateMapping.DisplayRequired);
        Assert.Equal(ExecutionStateMapping.Continuous, ExecutionStateMapping.ClearValue);
    }
}
