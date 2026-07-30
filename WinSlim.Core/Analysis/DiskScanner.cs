using System.Collections.Concurrent;
using System.Diagnostics;

namespace WinSlim.Core.Analysis;

/// <summary>
/// 只读磁盘扫描器：并行递归统计文件夹占用，收集大文件榜单。
/// 跳过重解析点（符号链接/Junction），忽略无权限目录，绝不修改任何文件。
/// </summary>
public sealed class DiskScanner
{
    /// <summary>大文件榜单的入榜门槛。</summary>
    public long LargeFileThresholdBytes { get; init; } = 500L * 1024 * 1024;

    /// <summary>榜单容量。</summary>
    public int LargeFileTop { get; init; } = 100;

    private sealed class ScanContext
    {
        public required CancellationToken Ct;
        public required IProgress<long>? Progress;
        public required long Threshold;
        public readonly ConcurrentBag<LargeFile> LargeFiles = new();
        public long FilesSeen;
        public int Errors;
    }

    public Task<DiskScanResult> ScanAsync(string rootPath, IProgress<long>? progress = null,
        CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            var sw = Stopwatch.StartNew();
            var ctx = new ScanContext { Ct = ct, Progress = progress, Threshold = LargeFileThresholdBytes };
            var root = ScanDirectory(rootPath, 0, ctx);
            var top = ctx.LargeFiles
                .OrderByDescending(f => f.SizeBytes)
                .Take(LargeFileTop)
                .ToList();
            return new DiskScanResult
            {
                Root = root,
                LargeFiles = top,
                ErrorCount = ctx.Errors,
                Elapsed = sw.Elapsed,
            };
        }, ct);
    }

    private static readonly EnumerationOptions EnumOptions = new()
    {
        IgnoreInaccessible = true,
        // 跳过重解析点，避免符号链接死循环；隐藏/系统文件照常统计
        AttributesToSkip = FileAttributes.ReparsePoint,
        RecurseSubdirectories = false,
    };

    private FolderNode ScanDirectory(string path, int depth, ScanContext ctx)
    {
        ctx.Ct.ThrowIfCancellationRequested();
        var node = new FolderNode
        {
            Name = Path.GetFileName(path) is { Length: > 0 } n ? n : path,
            FullPath = path,
        };

        long size = 0, files = 0;
        var subdirs = new List<string>();
        try
        {
            foreach (var entry in new DirectoryInfo(path).EnumerateFileSystemInfos("*", EnumOptions))
            {
                ctx.Ct.ThrowIfCancellationRequested();
                if (entry is DirectoryInfo di)
                {
                    subdirs.Add(di.FullName);
                }
                else if (entry is FileInfo fi)
                {
                    long len;
                    try { len = fi.Length; }
                    catch (Exception) { Interlocked.Increment(ref ctx.Errors); continue; }

                    size += len;
                    files++;
                    if (len >= ctx.Threshold)
                        ctx.LargeFiles.Add(new LargeFile(fi.FullName, len, fi.LastWriteTime));

                    var seen = Interlocked.Increment(ref ctx.FilesSeen);
                    if (seen % 4096 == 0)
                        ctx.Progress?.Report(seen);
                }
            }
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception)
        {
            Interlocked.Increment(ref ctx.Errors);
        }

        if (subdirs.Count > 0)
        {
            var children = new FolderNode[subdirs.Count];
            // 浅层并行加速（500GB < 2 分钟的关键），深层顺序避免线程爆炸
            if (depth < 2 && subdirs.Count > 1)
            {
                Parallel.For(0, subdirs.Count,
                    new ParallelOptions { CancellationToken = ctx.Ct },
                    i => children[i] = ScanDirectory(subdirs[i], depth + 1, ctx));
            }
            else
            {
                for (int i = 0; i < subdirs.Count; i++)
                    children[i] = ScanDirectory(subdirs[i], depth + 1, ctx);
            }

            foreach (var child in children)
            {
                node.Children.Add(child);
                size += child.SizeBytes;
                files += child.FileCount;
            }
            node.Children.Sort((a, b) => b.SizeBytes.CompareTo(a.SizeBytes));
        }

        node.SizeBytes = size;
        node.FileCount = files;
        return node;
    }
}
