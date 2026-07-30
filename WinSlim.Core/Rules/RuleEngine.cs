using System.Text.Json;
using System.Text.RegularExpressions;

namespace WinSlim.Core.Rules;

/// <summary>
/// 白名单规则引擎：加载 JSON 规则库并做 Dry-Run 扫描。
/// 本类只读——所有删除动作在 CleanupService 中执行且必须先经过这里的预览。
/// </summary>
public sealed class RuleEngine
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static IReadOnlyList<CleanupRule> LoadRules(string jsonPath)
    {
        var json = File.ReadAllText(jsonPath);
        var rules = JsonSerializer.Deserialize<List<CleanupRule>>(json, JsonOptions)
                    ?? throw new InvalidDataException($"规则文件解析失败: {jsonPath}");

        var duplicate = rules.GroupBy(r => r.Id, StringComparer.OrdinalIgnoreCase)
                             .FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null)
            throw new InvalidDataException($"规则 id 重复: {duplicate.Key}");
        return rules;
    }

    private static readonly EnumerationOptions FileOptionsFlat = new()
    {
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.ReparsePoint,
        RecurseSubdirectories = false,
    };

    private static readonly EnumerationOptions FileOptionsRecursive = new()
    {
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.ReparsePoint,
        RecurseSubdirectories = true,
    };

    /// <summary>扫描一条 Path 规则，返回命中文件列表与总大小。纯只读。</summary>
    public RuleScanResult Scan(CleanupRule rule, CancellationToken ct = default)
    {
        if (rule.Kind != RuleKind.Path)
            throw new ArgumentException($"特殊规则 {rule.Id} 应由 PreviewService 处理", nameof(rule));

        var cutoffUtc = DateTime.UtcNow.AddHours(-rule.MinFileAgeHours);
        var excludes = rule.ExcludePatterns.Select(WildcardToRegex).ToList();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var hits = new List<FileHit>();
        long total = 0;
        int errors = 0;

        var directories = rule.Paths
            .SelectMany(PathExpander.ExpandDirectories)
            .Distinct(StringComparer.OrdinalIgnoreCase);

        var options = rule.Recursive ? FileOptionsRecursive : FileOptionsFlat;
        foreach (var dir in directories)
        {
            foreach (var pattern in rule.FilePatterns)
            {
                ct.ThrowIfCancellationRequested();
                IEnumerable<FileInfo> files;
                try
                {
                    files = new DirectoryInfo(dir).EnumerateFiles(pattern, options);
                }
                catch (Exception)
                {
                    errors++;
                    continue;
                }

                using var enumerator = files.GetEnumerator();
                while (true)
                {
                    ct.ThrowIfCancellationRequested();
                    try
                    {
                        if (!enumerator.MoveNext())
                            break;
                    }
                    catch (Exception)
                    {
                        errors++;
                        break;
                    }

                    var fi = enumerator.Current;
                    try
                    {
                        if (!seen.Add(fi.FullName))
                            continue;

                        // 创建时间和修改时间都必须早于截止时间，防止清理正在使用的文件
                        if (rule.MinFileAgeHours > 0)
                        {
                            var newest = fi.LastWriteTimeUtc > fi.CreationTimeUtc
                                ? fi.LastWriteTimeUtc : fi.CreationTimeUtc;
                            if (newest > cutoffUtc)
                                continue;
                        }

                        if (excludes.Any(rx => rx.IsMatch(fi.FullName)))
                            continue;

                        hits.Add(new FileHit(fi.FullName, fi.Length, fi.LastWriteTimeUtc));
                        total += fi.Length;
                    }
                    catch (Exception)
                    {
                        errors++;
                    }
                }
            }
        }

        return new RuleScanResult { Rule = rule, Files = hits, TotalBytes = total, ErrorCount = errors };
    }

    internal static Regex WildcardToRegex(string wildcard)
    {
        var pattern = "^" + Regex.Escape(wildcard).Replace(@"\*", ".*").Replace(@"\?", ".") + "$";
        return new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.Compiled);
    }
}
