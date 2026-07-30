namespace WinSlim.Core.Analysis;

/// <summary>文件夹树节点，SizeBytes 含所有子目录。</summary>
public sealed class FolderNode
{
    public required string Name { get; init; }
    public required string FullPath { get; init; }
    public long SizeBytes { get; internal set; }
    public long FileCount { get; internal set; }
    public List<FolderNode> Children { get; } = new();
}

public sealed record LargeFile(string Path, long SizeBytes, DateTime LastWriteTime);

public sealed class DiskScanResult
{
    public required FolderNode Root { get; init; }
    public required IReadOnlyList<LargeFile> LargeFiles { get; init; }
    public int ErrorCount { get; init; }
    public TimeSpan Elapsed { get; init; }
}
