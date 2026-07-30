namespace WinSlim.Core.Rules;

/// <summary>把带环境变量和通配符段的路径模式展开为实际存在的目录列表。</summary>
public static class PathExpander
{
    private static readonly EnumerationOptions DirOptions = new()
    {
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.ReparsePoint,
        RecurseSubdirectories = false,
    };

    public static IReadOnlyList<string> ExpandDirectories(string pattern)
    {
        var expanded = Environment.ExpandEnvironmentVariables(pattern);
        var root = Path.GetPathRoot(expanded);
        if (string.IsNullOrEmpty(root))
            return Array.Empty<string>();

        var rest = expanded[root.Length..].Trim(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var segments = rest.Length == 0
            ? Array.Empty<string>()
            : rest.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        var current = new List<string> { root };
        foreach (var segment in segments)
        {
            var next = new List<string>();
            foreach (var dir in current)
            {
                if (segment.Contains('*') || segment.Contains('?'))
                {
                    try
                    {
                        next.AddRange(Directory.EnumerateDirectories(dir, segment, DirOptions));
                    }
                    catch (Exception)
                    {
                        // 无权限或已消失的目录：跳过
                    }
                }
                else
                {
                    var candidate = Path.Combine(dir, segment);
                    if (Directory.Exists(candidate))
                        next.Add(candidate);
                }
            }
            current = next;
            if (current.Count == 0)
                break;
        }
        return current;
    }
}
