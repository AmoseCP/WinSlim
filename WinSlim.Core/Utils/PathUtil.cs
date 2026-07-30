namespace WinSlim.Core.Utils;

public static class PathUtil
{
    /// <summary>为本地绝对路径加 \\?\ 前缀以支持超长路径（&gt;260 字符）。</summary>
    public static string ToExtendedPath(string path)
    {
        if (path.StartsWith(@"\\?\", StringComparison.Ordinal))
            return path;
        if (path.StartsWith(@"\\", StringComparison.Ordinal))
            return @"\\?\UNC\" + path[2..];
        return @"\\?\" + path;
    }

    /// <summary>去掉 \\?\ 前缀，得到用户可读的普通路径。</summary>
    public static string ToDisplayPath(string path)
    {
        if (path.StartsWith(@"\\?\UNC\", StringComparison.Ordinal))
            return @"\\" + path[8..];
        if (path.StartsWith(@"\\?\", StringComparison.Ordinal))
            return path[4..];
        return path;
    }
}
