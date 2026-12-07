using Trayforge.Core.Modules;
using Trayforge.Core.Shell;

namespace Trayforge.Core.Tests;

public class TrayMenuLabelTests
{
    [Fact]
    public void A_module_without_a_fault_is_labeled_with_its_name()
    {
        var label = TrayMenuLabel.Format(Snapshot("Keep Awake", fault: null));

        Assert.Equal("Keep Awake", label);
        Assert.DoesNotContain("failed", label, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void A_fault_is_included_once_when_the_menu_does_not_already_show_it()
    {
        var label = TrayMenuLabel.Format(Snapshot("Keep Awake", "The display request was refused."));

        Assert.Equal("Keep Awake (failed: The display request was refused.)", label);
        Assert.Equal(1, CountOf(label, "The display request was refused."));
    }

    [Fact]
    public void A_multiline_fault_is_shown_as_one_short_line()
    {
        var label = TrayMenuLabel.Format(Snapshot("Notes", "enable failed\r\n\tsecond line"));

        Assert.Equal("Notes (failed: enable failed second line)", label);
    }

    [Fact]
    public void A_long_fault_is_shortened()
    {
        var fault = new string('n', TrayMenuLabel.MaxFaultLength + 40);
        var label = TrayMenuLabel.Format(Snapshot("Notes", fault));

        Assert.StartsWith("Notes (failed: ", label, StringComparison.Ordinal);
        Assert.EndsWith(")", label, StringComparison.Ordinal);
        var shown = label["Notes (failed: ".Length..^1];
        Assert.True(shown.Length <= TrayMenuLabel.MaxFaultLength);
        Assert.EndsWith("...", shown, StringComparison.Ordinal);
        Assert.DoesNotContain(fault, label, StringComparison.Ordinal);
    }

    [Fact]
    public void Shortening_does_not_leave_a_trailing_space_before_the_ellipsis()
    {
        var fault = new string('n', TrayMenuLabel.MaxFaultLength - 4) + " " + new string('m', 30);
        var label = TrayMenuLabel.Format(Snapshot("Notes", fault));

        Assert.DoesNotContain(" ...", label, StringComparison.Ordinal);
        Assert.EndsWith("...)", label, StringComparison.Ordinal);
    }

    [Fact]
    public void A_blank_fault_keeps_the_failed_marker_without_an_empty_message()
    {
        var label = TrayMenuLabel.Format(Snapshot("Notes", " \r\n\t "));

        Assert.Equal("Notes (failed)", label);
    }

    private static int CountOf(string text, string value)
    {
        var count = 0;
        var start = 0;
        while (start < text.Length)
        {
            var found = text.IndexOf(value, start, StringComparison.Ordinal);
            if (found < 0)
            {
                return count;
            }

            count++;
            start = found + value.Length;
        }

        return count;
    }

    private static ModuleSnapshot Snapshot(string name, string? fault)
        => new(
            name.ToLowerInvariant().Replace(' ', '-'),
            name,
            "Description.",
            true,
            fault is null,
            fault is null,
            fault,
            ModuleSettingsSection.Empty);
}
