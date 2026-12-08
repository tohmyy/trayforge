using Trayforge.Core.Modules;
using Trayforge.Core.Tests.Support;

namespace Trayforge.Core.Tests;

public class ActivityLogTests
{
    [Fact]
    public void GetEntries_returns_newest_first_and_drops_the_oldest_past_the_bound()
    {
        var inner = new ListModuleLog();
        var log = new ActivityLog(3, inner);
        var notifications = 0;
        string? newestAtNotify = null;
        log.Changed += (_, _) =>
        {
            notifications++;
            newestAtNotify = log.GetEntries()[0].Message;
        };

        log.Info("alpha", "one");
        log.Info("beta", "two");
        log.ReportError("gamma", "three");

        var full = log.GetEntries();
        Assert.Equal(new[] { "three", "two", "one" }, full.Select(entry => entry.Message).ToArray());
        Assert.Equal("gamma", full[0].ModuleId);
        Assert.True(full[0].IsError);
        Assert.False(full[1].IsError);
        Assert.False(full[2].IsError);

        var error = new InvalidOperationException("boom");
        log.ReportError("delta", "four", error);
        log.Info("epsilon", "five");

        Assert.Equal(new[] { "three", "two", "one" }, full.Select(entry => entry.Message).ToArray());

        var entries = log.GetEntries();
        Assert.Equal(3, entries.Count);
        Assert.Equal("epsilon", entries[0].ModuleId);
        Assert.Equal("five", entries[0].Message);
        Assert.False(entries[0].IsError);
        Assert.Equal("delta", entries[1].ModuleId);
        Assert.Equal("four InvalidOperationException: boom", entries[1].Message);
        Assert.True(entries[1].IsError);
        Assert.Equal("gamma", entries[2].ModuleId);
        Assert.Equal("three", entries[2].Message);
        Assert.True(entries[2].IsError);
        Assert.Equal("five", newestAtNotify);
        Assert.Equal(5, notifications);

        Assert.Equal(new[] { ("alpha", "one"), ("beta", "two"), ("epsilon", "five") }, inner.Infos.ToArray());
        Assert.Equal(("gamma", "three", null), inner.Errors[0]);
        Assert.Equal("delta", inner.Errors[1].ModuleId);
        Assert.Equal("four", inner.Errors[1].Message);
        Assert.Same(error, inner.Errors[1].Exception);
    }

    [Fact]
    public void Capacity_below_one_is_rejected()
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(() => new ActivityLog(0));
        Assert.Equal("capacity", error.ParamName);
    }
}
