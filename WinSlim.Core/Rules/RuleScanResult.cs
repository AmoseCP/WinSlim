namespace WinSlim.Core.Rules;

public readonly record struct FileHit(string Path, long SizeBytes, DateTime LastWriteTimeUtc);

/// <summary>一条规则的 Dry-Run 扫描结果（纯只读，不做任何删除）。</summary>
public sealed class RuleScanResult
{
    public required CleanupRule Rule { get; init; }
    public required IReadOnlyList<FileHit> Files { get; init; }
    public long TotalBytes { get; init; }
    public int ErrorCount { get; init; }

    /// <summary>特殊规则（回收站/休眠文件）没有文件列表，只有预估大小。</summary>
    public bool IsSpecial => Rule.Kind != RuleKind.Path;
}
