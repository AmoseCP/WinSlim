using WinSlim.Core.Advisory;
using WinSlim.Core.Rules;
using WinSlim.Core.Settings;

namespace WinSlim.Tests;

public class SettingsAndAdvisoryTests : IDisposable
{
    private readonly TempDir _dir = new();
    public void Dispose() => _dir.Dispose();

    [Fact]
    public void Settings_RoundTrip()
    {
        var service = new SettingsService(_dir.Sub("settings.json"));
        var settings = new AppSettings { QuarantineRetentionDays = 30 };
        settings.DisabledRuleIds.Add("user-temp");
        service.Save(settings);

        var loaded = service.Load();

        Assert.Equal(30, loaded.QuarantineRetentionDays);
        Assert.Contains("user-temp", loaded.DisabledRuleIds);
    }

    [Fact]
    public void Settings_MissingFile_ReturnsDefaults()
    {
        var service = new SettingsService(_dir.Sub("nope.json"));
        var loaded = service.Load();
        Assert.Equal(14, loaded.QuarantineRetentionDays);
    }

    [Fact]
    public void IsRuleEnabled_UserOverridesBeatDefaults()
    {
        var onByDefault = new CleanupRule { Id = "on", Name = "n", EnabledByDefault = true };
        var offByDefault = new CleanupRule { Id = "off", Name = "n", EnabledByDefault = false };
        var settings = new AppSettings();

        Assert.True(SettingsService.IsRuleEnabled(settings, onByDefault));
        Assert.False(SettingsService.IsRuleEnabled(settings, offByDefault));

        settings.DisabledRuleIds.Add("on");
        settings.EnabledRuleIds.Add("off");

        Assert.False(SettingsService.IsRuleEnabled(settings, onByDefault));
        Assert.True(SettingsService.IsRuleEnabled(settings, offByDefault));
    }

    [Fact]
    public void DuplicateFinder_GroupsIdenticalContentOnly()
    {
        _dir.CreateFile("a1.bin", "identical-content-xxxx");
        _dir.CreateFile(@"sub\a2.bin", "identical-content-xxxx");
        _dir.CreateFile("same-size.bin", "different-content-yyy!");
        _dir.CreateFile("small.bin", "x");

        var groups = DuplicateFinder.Find(_dir.Path, minSizeBytes: 2);

        var group = Assert.Single(groups);
        Assert.Equal(2, group.Paths.Count);
        Assert.Equal(22, group.FileSizeBytes);
        Assert.Equal(22, group.WastedBytes);
    }

    [Fact]
    public void DuplicateFinder_RespectsMinSize()
    {
        _dir.CreateFile("t1.bin", "tiny");
        _dir.CreateFile("t2.bin", "tiny");

        var groups = DuplicateFinder.Find(_dir.Path, minSizeBytes: 1024);

        Assert.Empty(groups);
    }
}
