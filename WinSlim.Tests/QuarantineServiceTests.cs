using WinSlim.Core.Quarantine;

namespace WinSlim.Tests;

public class QuarantineServiceTests : IDisposable
{
    private readonly TempDir _dir = new();
    private readonly QuarantineService _service;

    public QuarantineServiceTests()
    {
        _service = new QuarantineService(
            dbPath: _dir.Sub("quarantine.db"),
            fixedRootOverride: _dir.Sub("Quarantine"));
    }

    public void Dispose() => _dir.Dispose();

    [Fact]
    public void Quarantine_MovesFileAndIndexes()
    {
        var file = _dir.CreateFile(@"data\victim.txt", "hello");

        var entry = _service.Quarantine(file, "test-rule", "batch1");

        Assert.False(File.Exists(file), "原文件应已被移走");
        Assert.True(File.Exists(entry.QuarantinePath), "文件应在隔离区");
        Assert.Equal("hello", File.ReadAllText(entry.QuarantinePath));
        Assert.Equal(5, entry.SizeBytes);

        var active = _service.GetActiveEntries();
        Assert.Single(active);
        Assert.Equal(file, active[0].OriginalPath);
    }

    [Fact]
    public void Restore_ReturnsFileToOriginalPathIntact()
    {
        var file = _dir.CreateFile(@"data\restore-me.txt", "precious content");
        var entry = _service.Quarantine(file, "test-rule", "batch1");

        var restoredPath = _service.Restore(entry.Id);

        Assert.Equal(file, restoredPath);
        Assert.True(File.Exists(file));
        Assert.Equal("precious content", File.ReadAllText(file));
        Assert.Empty(_service.GetActiveEntries());
    }

    [Fact]
    public void Restore_WhenOriginalOccupied_UsesUniqueName()
    {
        var file = _dir.CreateFile("conflict.txt", "v1");
        var entry = _service.Quarantine(file, "test-rule", "batch1");
        _dir.CreateFile("conflict.txt", "v2"); // 原位置又出现了同名文件

        var restoredPath = _service.Restore(entry.Id);

        Assert.NotEqual(file, restoredPath);
        Assert.Equal("v1", File.ReadAllText(restoredPath));
        Assert.Equal("v2", File.ReadAllText(file));
    }

    [Fact]
    public void Quarantine_ReadOnlyFile_Succeeds()
    {
        var file = _dir.CreateFile("readonly.txt");
        File.SetAttributes(file, FileAttributes.ReadOnly);

        var entry = _service.Quarantine(file, "test-rule", "batch1");

        Assert.True(File.Exists(entry.QuarantinePath));
    }

    [Fact]
    public void Quarantine_LockedFile_ThrowsIOException()
    {
        var file = _dir.CreateFile("locked.txt");
        using var _ = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None);

        Assert.Throws<IOException>(() => _service.Quarantine(file, "test-rule", "batch1"));
        Assert.Empty(_service.GetActiveEntries()); // 失败的登记必须被撤销
    }

    [Fact]
    public void PurgeExpired_OnlyRemovesEntriesPastRetention()
    {
        var file = _dir.CreateFile("young.txt");
        var entry = _service.Quarantine(file, "test-rule", "batch1");

        var (count, _) = _service.PurgeExpired(retentionDays: 30);
        Assert.Equal(0, count);
        Assert.True(File.Exists(entry.QuarantinePath));

        (count, _) = _service.PurgeExpired(retentionDays: 0);
        Assert.Equal(1, count);
        Assert.False(File.Exists(entry.QuarantinePath));
        Assert.Empty(_service.GetActiveEntries());
    }

    [Fact]
    public void PurgeAll_PhysicallyDeletesEverything()
    {
        var e1 = _service.Quarantine(_dir.CreateFile("a.txt"), "r", "b");
        var e2 = _service.Quarantine(_dir.CreateFile("b.txt"), "r", "b");

        var (count, _) = _service.PurgeAll();

        Assert.Equal(2, count);
        Assert.False(File.Exists(e1.QuarantinePath));
        Assert.False(File.Exists(e2.QuarantinePath));
    }

    [Fact]
    public void GetActiveEntries_SearchFiltersByOriginalPath()
    {
        _service.Quarantine(_dir.CreateFile(@"alpha\one.txt"), "r", "b");
        _service.Quarantine(_dir.CreateFile(@"beta\two.txt"), "r", "b");

        var found = _service.GetActiveEntries("alpha");

        Assert.Single(found);
        Assert.Contains("alpha", found[0].OriginalPath);
    }

    [Fact]
    public void SameNameFilesOnSameDay_GetUniqueQuarantineNames()
    {
        var f1 = _dir.CreateFile(@"same\dup.txt", "first");
        var e1 = _service.Quarantine(f1, "r", "b");
        var f2 = _dir.CreateFile(@"same\dup.txt", "second"); // 同目录同名再次出现
        var e2 = _service.Quarantine(f2, "r", "b");

        Assert.NotEqual(e1.QuarantinePath, e2.QuarantinePath);
        Assert.Equal("first", File.ReadAllText(e1.QuarantinePath));
        Assert.Equal("second", File.ReadAllText(e2.QuarantinePath));
    }
}
