using WinSlim.Core;
using WinSlim.Core.Rules;

namespace WinSlim.Tests;

public class RuleEngineTests : IDisposable
{
    private readonly TempDir _dir = new();
    private readonly RuleEngine _engine = new();

    public void Dispose() => _dir.Dispose();

    private CleanupRule MakeRule(Action<CleanupRule>? configure = null)
    {
        var rule = new CleanupRule
        {
            Id = "test-rule",
            Name = "测试规则",
            Level = RuleLevel.A,
            Paths = { _dir.Path },
        };
        configure?.Invoke(rule);
        return rule;
    }

    [Fact]
    public void Scan_MatchesFilePatterns()
    {
        _dir.CreateFile("a.tmp");
        _dir.CreateFile("b.tmp");
        _dir.CreateFile("keep.txt");

        var rule = MakeRule(r => r.FilePatterns = new() { "*.tmp" });
        var result = _engine.Scan(rule);

        Assert.Equal(2, result.Files.Count);
        Assert.All(result.Files, f => Assert.EndsWith(".tmp", f.Path));
    }

    [Fact]
    public void Scan_ComputesTotalBytes()
    {
        _dir.CreateFile("a.bin", new string('x', 1000));
        _dir.CreateFile("b.bin", new string('y', 500));

        var result = _engine.Scan(MakeRule());

        Assert.Equal(1500, result.TotalBytes);
    }

    [Fact]
    public void Scan_SkipsFilesNewerThanMinAge()
    {
        var old = DateTime.UtcNow.AddHours(-72);
        _dir.CreateFile("old.tmp", lastWriteUtc: old, creationUtc: old);
        _dir.CreateFile("fresh.tmp"); // 刚创建

        var rule = MakeRule(r => r.MinFileAgeHours = 48);
        var result = _engine.Scan(rule);

        var hit = Assert.Single(result.Files);
        Assert.EndsWith("old.tmp", hit.Path);
    }

    [Fact]
    public void Scan_MinAge_UsesNewestOfCreationAndWrite()
    {
        // 修改时间很老，但创建时间是刚刚（例如刚被复制过来的文件）→ 不应命中
        _dir.CreateFile("copied.tmp",
            lastWriteUtc: DateTime.UtcNow.AddHours(-72),
            creationUtc: DateTime.UtcNow);

        var rule = MakeRule(r => r.MinFileAgeHours = 48);
        var result = _engine.Scan(rule);

        Assert.Empty(result.Files);
    }

    [Fact]
    public void Scan_RespectsExcludePatterns()
    {
        _dir.CreateFile("delete-me.log");
        _dir.CreateFile("important.log");

        var rule = MakeRule(r => r.ExcludePatterns = new() { "*important*" });
        var result = _engine.Scan(rule);

        var hit = Assert.Single(result.Files);
        Assert.EndsWith("delete-me.log", hit.Path);
    }

    [Fact]
    public void Scan_NonRecursive_IgnoresSubdirectories()
    {
        _dir.CreateFile("top.tmp");
        _dir.CreateFile(@"sub\nested.tmp");

        var rule = MakeRule(r => r.Recursive = false);
        var result = _engine.Scan(rule);

        var hit = Assert.Single(result.Files);
        Assert.EndsWith("top.tmp", hit.Path);
    }

    [Fact]
    public void Scan_Recursive_IncludesSubdirectories()
    {
        _dir.CreateFile("top.tmp");
        _dir.CreateFile(@"sub\deeper\nested.tmp");

        var result = _engine.Scan(MakeRule());

        Assert.Equal(2, result.Files.Count);
    }

    [Fact]
    public void Scan_MissingDirectory_ReturnsEmptyWithoutThrowing()
    {
        var rule = MakeRule(r =>
        {
            r.Paths = new() { Path.Combine(_dir.Path, "does-not-exist") };
        });

        var result = _engine.Scan(rule);

        Assert.Empty(result.Files);
        Assert.Equal(0, result.TotalBytes);
    }

    [Fact]
    public void Scan_OverlappingPatterns_DoNotDoubleCount()
    {
        _dir.CreateFile("a.tmp", new string('x', 100));

        var rule = MakeRule(r => r.FilePatterns = new() { "*.tmp", "a.*" });
        var result = _engine.Scan(rule);

        Assert.Single(result.Files);
        Assert.Equal(100, result.TotalBytes);
    }

    [Fact]
    public void PathExpander_ExpandsWildcardSegments()
    {
        _dir.CreateFile(@"Profile1\Cache\x.bin");
        _dir.CreateFile(@"Profile2\Cache\y.bin");
        _dir.CreateFile(@"Profile3\NoCache\z.bin");

        var dirs = PathExpander.ExpandDirectories(Path.Combine(_dir.Path, "*", "Cache"));

        Assert.Equal(2, dirs.Count);
        Assert.All(dirs, d => Assert.EndsWith("Cache", d));
    }

    [Fact]
    public void PathExpander_ExpandsEnvironmentVariables()
    {
        Environment.SetEnvironmentVariable("WINSLIM_TEST_ROOT", _dir.Path);
        try
        {
            var dirs = PathExpander.ExpandDirectories("%WINSLIM_TEST_ROOT%");
            var dir = Assert.Single(dirs);
            Assert.Equal(_dir.Path, dir);
        }
        finally
        {
            Environment.SetEnvironmentVariable("WINSLIM_TEST_ROOT", null);
        }
    }

    [Fact]
    public void PathExpander_NonExistingPath_ReturnsEmpty()
    {
        var dirs = PathExpander.ExpandDirectories(Path.Combine(_dir.Path, "nope", "*", "Cache"));
        Assert.Empty(dirs);
    }

    [Fact]
    public void LoadRules_BuiltinRulesFileIsValid()
    {
        var rules = RuleEngine.LoadRules(AppPaths.RulesPath);

        Assert.NotEmpty(rules);
        Assert.All(rules, r =>
        {
            Assert.False(string.IsNullOrWhiteSpace(r.Id));
            Assert.False(string.IsNullOrWhiteSpace(r.Name));
            Assert.False(string.IsNullOrWhiteSpace(r.Description));
            Assert.False(string.IsNullOrWhiteSpace(r.Impact));
            if (r.Kind == RuleKind.Path)
                Assert.NotEmpty(r.Paths);
        });
        // C 级规则不进规则库（由 Advisory 模块单独实现，仅展示）
        Assert.DoesNotContain(rules, r => r.Level == RuleLevel.C);
        // 危险等级的规则绝不能默认开启
        Assert.All(rules.Where(r => r.Level == RuleLevel.B),
            r => Assert.False(r.EnabledByDefault, $"B 级规则 {r.Id} 不允许默认开启"));
    }
}
