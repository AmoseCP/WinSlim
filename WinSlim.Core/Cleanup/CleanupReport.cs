namespace WinSlim.Core.Cleanup;

public sealed record SkippedFile(string Path, string Reason);

public sealed class RuleCleanupResult
{
    public required string RuleId { get; init; }
    public required string RuleName { get; init; }
    public int MovedCount { get; set; }
    public long FreedBytes { get; set; }
    public List<SkippedFile> Skipped { get; } = new();
    /// <summary>特殊规则的补充说明（如"已通过系统 API 清空"）。</summary>
    public string? Note { get; set; }
}

public sealed class CleanupReport
{
    public required string BatchId { get; init; }
    public DateTime StartedAt { get; init; } = DateTime.Now;
    public List<RuleCleanupResult> Results { get; } = new();
    public long TotalFreedBytes => Results.Sum(r => r.FreedBytes);
    public int TotalMoved => Results.Sum(r => r.MovedCount);
    public int TotalSkipped => Results.Sum(r => r.Skipped.Count);
}
