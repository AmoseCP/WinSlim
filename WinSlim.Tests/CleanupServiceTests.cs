using WinSlim.Core.Cleanup;
using WinSlim.Core.Logging;
using WinSlim.Core.Quarantine;
using WinSlim.Core.Rules;

namespace WinSlim.Tests;

public class CleanupServiceTests : IDisposable
{
    private readonly TempDir _dir = new();
    private readonly QuarantineService _quarantine;
    private readonly CleanupService _cleanup;
    private readonly RuleEngine _engine = new();

    public CleanupServiceTests()
    {
        _quarantine = new QuarantineService(_dir.Sub("q.db"), _dir.Sub("Quarantine"));
        _cleanup = new CleanupService(_quarantine, new LogService(_dir.Sub("logs")));
    }

    public void Dispose() => _dir.Dispose();

    private RuleScanResult ScanTestRule()
    {
        var rule = new CleanupRule
        {
            Id = "cleanup-test",
            Name = "清理测试",
            Level = RuleLevel.A,
            Paths = { _dir.Sub("target") },
        };
        return _engine.Scan(rule);
    }

    [Fact]
    public void Execute_MovesAllFilesToQuarantine()
    {
        _dir.CreateFile(@"target\a.tmp", "aaaa");
        _dir.CreateFile(@"target\sub\b.tmp", "bb");
        var preview = ScanTestRule();

        var report = _cleanup.Execute(new[] { preview });

        Assert.Equal(2, report.TotalMoved);
        Assert.Equal(6, report.TotalFreedBytes);
        Assert.Equal(0, report.TotalSkipped);
        Assert.False(File.Exists(_dir.Sub(@"target\a.tmp")));
        Assert.Equal(2, _quarantine.GetActiveEntries().Count);
    }

    [Fact]
    public void Execute_LockedFile_IsSkippedWithoutAbortingOthers()
    {
        _dir.CreateFile(@"target\free1.tmp");
        var locked = _dir.CreateFile(@"target\locked.tmp");
        _dir.CreateFile(@"target\free2.tmp");
        var preview = ScanTestRule();

        using (new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var report = _cleanup.Execute(new[] { preview });

            Assert.Equal(2, report.TotalMoved);
            var skipped = Assert.Single(report.Results[0].Skipped);
            Assert.Equal(locked, skipped.Path);
            Assert.Contains("占用", skipped.Reason);
        }
        Assert.True(File.Exists(locked), "被占用的文件必须原地保留");
    }

    [Fact]
    public void Execute_FileVanishedAfterPreview_NotAnError()
    {
        var file = _dir.CreateFile(@"target\ghost.tmp");
        var preview = ScanTestRule();
        File.Delete(file); // 预览后、执行前文件消失

        var report = _cleanup.Execute(new[] { preview });

        Assert.Equal(0, report.TotalMoved);
        Assert.Equal(0, report.TotalSkipped);
    }

    [Fact]
    public void Execute_ThenRestore_FullRoundTrip()
    {
        var file = _dir.CreateFile(@"target\roundtrip.tmp", "round trip data");
        var preview = ScanTestRule();

        _cleanup.Execute(new[] { preview });
        Assert.False(File.Exists(file));

        var entry = Assert.Single(_quarantine.GetActiveEntries());
        var restored = _quarantine.Restore(entry.Id);

        Assert.Equal(file, restored);
        Assert.Equal("round trip data", File.ReadAllText(file));
    }
}
