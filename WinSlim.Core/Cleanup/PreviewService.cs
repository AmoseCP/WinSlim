using WinSlim.Core.Rules;
using WinSlim.Core.SystemIntegration;

namespace WinSlim.Core.Cleanup;

/// <summary>
/// Dry-Run 预览：对每条启用的规则做只读扫描，汇总"能删什么、能释放多少"。
/// 任何清理必须先经过这里，用户确认后 CleanupService 才会执行。
/// </summary>
public sealed class PreviewService
{
    private readonly RuleEngine _engine = new();

    public async Task<IReadOnlyList<RuleScanResult>> BuildAsync(
        IEnumerable<CleanupRule> rules, CancellationToken ct = default)
    {
        var list = rules.ToList();
        var results = new RuleScanResult?[list.Count];
        await Task.Run(() =>
        {
            Parallel.For(0, list.Count, new ParallelOptions { CancellationToken = ct },
                i => results[i] = BuildOne(list[i], ct));
        }, ct);
        return results.Where(r => r is not null).Cast<RuleScanResult>().ToList();
    }

    private RuleScanResult BuildOne(CleanupRule rule, CancellationToken ct)
    {
        switch (rule.Kind)
        {
            case RuleKind.RecycleBin:
            {
                var (bytes, _) = RecycleBinService.Query();
                return new RuleScanResult
                {
                    Rule = rule,
                    Files = Array.Empty<FileHit>(),
                    TotalBytes = bytes,
                };
            }
            case RuleKind.Hibernation:
            {
                return new RuleScanResult
                {
                    Rule = rule,
                    Files = Array.Empty<FileHit>(),
                    TotalBytes = HibernationService.GetHiberfilSize(),
                };
            }
            default:
                return _engine.Scan(rule, ct);
        }
    }
}
