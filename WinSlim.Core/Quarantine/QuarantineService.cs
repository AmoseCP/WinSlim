using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;
using WinSlim.Core.Utils;

namespace WinSlim.Core.Quarantine;

/// <summary>
/// 隔离区：删除 = 移动到同盘的隔离目录并在 SQLite 登记，保留期内可一键还原。
/// 写入顺序为"先登记(Pending) → 移动 → 确认(Active)"，
/// 配合 <see cref="Reconcile"/> 保证强制关机后索引与磁盘一致。
/// </summary>
public sealed class QuarantineService
{
    public const string RootFolderName = "WinSlim.Quarantine";

    private readonly string _dbPath;
    private readonly string? _fixedRoot;
    private readonly object _lock = new();

    /// <param name="dbPath">SQLite 索引文件路径。</param>
    /// <param name="fixedRootOverride">测试用：固定隔离区根目录。默认为每个磁盘根下的 WinSlim.Quarantine。</param>
    public QuarantineService(string dbPath, string? fixedRootOverride = null)
    {
        _dbPath = dbPath;
        _fixedRoot = fixedRootOverride;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(dbPath))!);
        using var conn = Open();
        Execute(conn, """
            CREATE TABLE IF NOT EXISTS entries(
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                batch_id TEXT NOT NULL,
                rule_id TEXT NOT NULL,
                original_path TEXT NOT NULL,
                quarantine_path TEXT NOT NULL,
                size_bytes INTEGER NOT NULL,
                quarantined_at TEXT NOT NULL,
                state INTEGER NOT NULL DEFAULT 0
            );
            CREATE INDEX IF NOT EXISTS idx_entries_state ON entries(state);
            """);
        Reconcile();
    }

    private SqliteConnection Open()
    {
        var conn = new SqliteConnection($"Data Source={_dbPath}");
        conn.Open();
        return conn;
    }

    private static void Execute(SqliteConnection conn, string sql, params (string, object)[] args)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (name, value) in args)
            cmd.Parameters.AddWithValue(name, value);
        cmd.ExecuteNonQuery();
    }

    /// <summary>该文件所在磁盘对应的隔离区根目录（保证同盘移动，瞬间完成且不额外占空间）。</summary>
    public string GetQuarantineRoot(string forPath)
    {
        if (_fixedRoot is not null)
            return _fixedRoot;
        var volume = Path.GetPathRoot(Path.GetFullPath(forPath))
                     ?? throw new ArgumentException($"无法确定磁盘根: {forPath}");
        return Path.Combine(volume, RootFolderName);
    }

    /// <summary>把文件移入隔离区。失败（占用/权限）抛出异常，由调用方记录并跳过。</summary>
    public QuarantineEntry Quarantine(string filePath, string ruleId, string batchId)
    {
        var fullPath = Path.GetFullPath(filePath);
        var fileInfo = new FileInfo(PathUtil.ToExtendedPath(fullPath));
        long size = fileInfo.Length;

        var destDir = Path.Combine(
            GetQuarantineRoot(fullPath),
            DateTime.Now.ToString("yyyyMMdd"),
            HashPath(Path.GetDirectoryName(fullPath) ?? fullPath));
        Directory.CreateDirectory(PathUtil.ToExtendedPath(destDir));
        TryHideRoot(GetQuarantineRoot(fullPath));

        var destPath = MakeUnique(destDir, Path.GetFileName(fullPath));
        var nowUtc = DateTime.UtcNow;

        lock (_lock)
        {
            long id;
            using (var conn = Open())
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    INSERT INTO entries(batch_id, rule_id, original_path, quarantine_path, size_bytes, quarantined_at, state)
                    VALUES ($batch, $rule, $orig, $dest, $size, $at, 0);
                    SELECT last_insert_rowid();
                    """;
                cmd.Parameters.AddWithValue("$batch", batchId);
                cmd.Parameters.AddWithValue("$rule", ruleId);
                cmd.Parameters.AddWithValue("$orig", fullPath);
                cmd.Parameters.AddWithValue("$dest", destPath);
                cmd.Parameters.AddWithValue("$size", size);
                cmd.Parameters.AddWithValue("$at", nowUtc.ToString("o"));
                id = (long)cmd.ExecuteScalar()!;
            }

            try
            {
                ClearReadOnly(fullPath);
                File.Move(PathUtil.ToExtendedPath(fullPath), PathUtil.ToExtendedPath(destPath));
            }
            catch (Exception)
            {
                // 移动失败：撤销登记，把异常抛给调用方记录
                using var conn = Open();
                Execute(conn, "DELETE FROM entries WHERE id=$id", ("$id", id));
                throw;
            }

            using (var conn = Open())
            {
                Execute(conn, "UPDATE entries SET state=1 WHERE id=$id", ("$id", id));
            }
            return new QuarantineEntry(id, batchId, ruleId, fullPath, destPath, size, nowUtc, QuarantineState.Active);
        }
    }

    /// <summary>还原一个隔离项到原路径。返回实际还原到的路径。</summary>
    public string Restore(long id)
    {
        lock (_lock)
        {
            var entry = GetById(id) ?? throw new InvalidOperationException($"隔离项 {id} 不存在");
            if (entry.State != QuarantineState.Active)
                throw new InvalidOperationException($"隔离项 {id} 状态为 {entry.State}，无法还原");

            var target = entry.OriginalPath;
            Directory.CreateDirectory(PathUtil.ToExtendedPath(Path.GetDirectoryName(target)!));
            if (File.Exists(PathUtil.ToExtendedPath(target)))
                target = MakeUnique(Path.GetDirectoryName(target)!, Path.GetFileName(target));

            File.Move(PathUtil.ToExtendedPath(entry.QuarantinePath), PathUtil.ToExtendedPath(target));

            using var conn = Open();
            Execute(conn, "UPDATE entries SET state=2 WHERE id=$id", ("$id", id));
            return target;
        }
    }

    /// <summary>物理删除保留期已过的隔离项。返回删除数量与释放字节数。</summary>
    public (int Count, long Bytes) PurgeExpired(int retentionDays)
        => Purge(DateTime.UtcNow.AddDays(-retentionDays));

    /// <summary>手动清空整个隔离区（物理删除全部 Active 项）。</summary>
    public (int Count, long Bytes) PurgeAll() => Purge(null);

    private (int Count, long Bytes) Purge(DateTime? beforeUtc)
    {
        lock (_lock)
        {
            var candidates = QueryEntries("state = 1").Where(e =>
                beforeUtc is null || e.QuarantinedAtUtc < beforeUtc).ToList();

            int count = 0;
            long bytes = 0;
            using var conn = Open();
            foreach (var entry in candidates)
            {
                try
                {
                    ClearReadOnly(entry.QuarantinePath);
                    File.Delete(PathUtil.ToExtendedPath(entry.QuarantinePath));
                }
                catch (FileNotFoundException) { /* 已不存在，照常标记 */ }
                catch (DirectoryNotFoundException) { }
                catch (Exception)
                {
                    continue; // 删除失败的下次再试
                }
                Execute(conn, "UPDATE entries SET state=3 WHERE id=$id", ("$id", entry.Id));
                count++;
                bytes += entry.SizeBytes;
            }
            return (count, bytes);
        }
    }

    /// <summary>隔离区中的有效条目，最新的在前。</summary>
    public IReadOnlyList<QuarantineEntry> GetActiveEntries(string? search = null)
    {
        var entries = QueryEntries("state = 1");
        if (!string.IsNullOrWhiteSpace(search))
            entries = entries
                .Where(e => e.OriginalPath.Contains(search, StringComparison.OrdinalIgnoreCase))
                .ToList();
        return entries.OrderByDescending(e => e.QuarantinedAtUtc).ToList();
    }

    public long GetActiveTotalBytes() => GetActiveEntries().Sum(e => e.SizeBytes);

    /// <summary>
    /// 崩溃恢复：Pending 条目若隔离文件已存在则确认为 Active；
    /// 若原文件还在原地（移动未发生）则删除登记。
    /// </summary>
    private void Reconcile()
    {
        foreach (var entry in QueryEntries("state = 0"))
        {
            using var conn = Open();
            if (File.Exists(PathUtil.ToExtendedPath(entry.QuarantinePath)))
                Execute(conn, "UPDATE entries SET state=1 WHERE id=$id", ("$id", entry.Id));
            else
                Execute(conn, "DELETE FROM entries WHERE id=$id", ("$id", entry.Id));
        }
    }

    private QuarantineEntry? GetById(long id) =>
        QueryEntries("id = " + id).FirstOrDefault();

    private List<QuarantineEntry> QueryEntries(string where)
    {
        var list = new List<QuarantineEntry>();
        using var conn = Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"""
            SELECT id, batch_id, rule_id, original_path, quarantine_path, size_bytes, quarantined_at, state
            FROM entries WHERE {where}
            """;
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new QuarantineEntry(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetInt64(5),
                DateTime.Parse(reader.GetString(6), null, System.Globalization.DateTimeStyles.RoundtripKind),
                (QuarantineState)reader.GetInt32(7)));
        }
        return list;
    }

    private static string HashPath(string path)
    {
        var bytes = SHA1.HashData(Encoding.UTF8.GetBytes(path.ToLowerInvariant()));
        return Convert.ToHexString(bytes)[..12];
    }

    private static string MakeUnique(string directory, string fileName)
    {
        var candidate = Path.Combine(directory, fileName);
        if (!File.Exists(PathUtil.ToExtendedPath(candidate)))
            return candidate;
        var name = Path.GetFileNameWithoutExtension(fileName);
        var ext = Path.GetExtension(fileName);
        for (int i = 1; ; i++)
        {
            candidate = Path.Combine(directory, $"{name}_{i}{ext}");
            if (!File.Exists(PathUtil.ToExtendedPath(candidate)))
                return candidate;
        }
    }

    private static void ClearReadOnly(string path)
    {
        try
        {
            var ext = PathUtil.ToExtendedPath(path);
            var attrs = File.GetAttributes(ext);
            if (attrs.HasFlag(FileAttributes.ReadOnly))
                File.SetAttributes(ext, attrs & ~FileAttributes.ReadOnly);
        }
        catch (Exception)
        {
            // 属性读取失败就让后续 Move 自己报错
        }
    }

    private static void TryHideRoot(string root)
    {
        try
        {
            var di = new DirectoryInfo(root);
            if (di.Exists && !di.Attributes.HasFlag(FileAttributes.Hidden))
                di.Attributes |= FileAttributes.Hidden;
        }
        catch (Exception) { }
    }
}
