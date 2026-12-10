using Trayforge.Core.Modules;
using Trayforge.Core.Tests.Support;

namespace Trayforge.Core.Tests;

public class ModuleRegistryTests
{
    [Fact]
    public void Register_exposes_factories_in_registration_order()
    {
        var registry = new ModuleRegistry();
        registry.Register(new FakeFactory("alpha", "Alpha", "First module."));
        registry.Register(new FakeFactory("beta", "Beta", "Second module."));

        var ids = registry.Factories.Select(factory => factory.Id).ToArray();

        Assert.Equal(new[] { "alpha", "beta" }, ids);
        Assert.True(registry.Contains("alpha"));
        Assert.False(registry.Contains("missing"));
    }

    [Fact]
    public void Register_rejects_a_duplicate_id()
    {
        var registry = new ModuleRegistry();
        registry.Register(new FakeFactory("keep-awake", "Keep Awake", "Stays awake."));

        var error = Assert.Throws<ArgumentException>(() =>
            registry.Register(new FakeFactory("keep-awake", "Again", "Duplicate.")));

        Assert.Contains("keep-awake", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Register_rejects_an_invalid_id_and_a_blank_name()
    {
        var registry = new ModuleRegistry();

        Assert.Throws<ArgumentException>(() => registry.Register(new FakeFactory("Keep Awake", "Name", "Description.")));
        Assert.Throws<ArgumentException>(() => registry.Register(new FakeFactory("ok", "   ", "Description.")));
    }

    [Fact]
    public void Setting_section_rejects_duplicate_and_invalid_keys()
    {
        Assert.Throws<ArgumentException>(() => new SettingField("keep-display", "Label", null, SettingKind.Boolean));
        Assert.Throws<ArgumentException>(() => new ModuleSettingsSection(
            "Options",
            new[]
            {
                new SettingField("same", "One", null, SettingKind.Boolean),
                new SettingField("same", "Two", null, SettingKind.Text)
            }));
        Assert.Throws<ArgumentException>(() => new SettingField(
            "maxEntries",
            "Maximum",
            null,
            SettingKind.Number,
            intDefault: 0,
            intMinimum: 1,
            intMaximum: 10));
        Assert.Throws<ArgumentException>(() => new ModuleSettingsSection(
            "History",
            new[] { new SettingField("clearHistory", "Clear", null, SettingKind.Boolean) },
            new[] { new SettingAction("clearHistory", "Clear history", null) }));
    }
}
