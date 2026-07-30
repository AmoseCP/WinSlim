using System.Security.Cryptography;

namespace WinSlim.Core.Advisory;

public sealed record DuplicateGroup(long FileSizeBytes, string Sha256, IReadOnlyList<string> Paths)
{
    /// <summary>组内除保留一份外可省下的空间。</summary>
    public long WastedBytes => FileSizeBytes * (Paths.Count - 1);
}

/// <summary>
/// 重复文件检测（C 级，仅展示分组结果，不提供删除）。
/// 先按大小分组，同大小的再做 SHA-256 全量哈希比对，避免误判。
/// </summary>
public static class DuplicateFinder
{
    private static readonly EnumerationOptions ScanOptions = new()
    {
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.ReparsePoint,
        RecurseSubdirectories = true,
    };

    public static List<DuplicateGroup> Find(string root, long minSizeBytes,
        IProgress<string>? progress = null, CancellationToken ct = default)
    {
        // 第一轮：按大小分组
        var bySize = new Dictionary<long, List<string>>();
        foreach (var fi in new DirectoryInfo(root).EnumerateFiles("*", ScanOptions))
        {
            ct.ThrowIfCancellationRequested();
            long len;
            try { len = fi.Length; } catch (Exception) { continue; }
            if (len < minSizeBytes)
                continue;
            if (!bySize.TryGetValue(len, out var list))
                bySize[len] = list = new List<string>();
            list.Add(fi.FullName);
        }

        // 第二轮：同大小的做全量哈希
        var groups = new List<DuplicateGroup>();
        foreach (var (size, paths) in bySize.Where(kv => kv.Value.Count > 1))
        {
            ct.ThrowIfCancellationRequested();
            var byHash = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (var path in paths)
            {
                ct.ThrowIfCancellationRequested();
                progress?.Report($"正在比对: {Path.GetFileName(path)}");
                string hash;
                try
                {
                    using var stream = File.OpenRead(path);
                    hash = Convert.ToHexString(SHA256.HashData(stream));
                }
                catch (Exception)
                {
                    continue; // 读不了的文件不参与比对
                }
                if (!byHash.TryGetValue(hash, out var list))
                    byHash[hash] = list = new List<string>();
                list.Add(path);
            }

            groups.AddRange(byHash
                .Where(kv => kv.Value.Count > 1)
                .Select(kv => new DuplicateGroup(size, kv.Key, kv.Value)));
        }

        return groups.OrderByDescending(g => g.WastedBytes).ToList();
    }
}
