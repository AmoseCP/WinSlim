using Microsoft.Win32;

namespace WinSlim.Core.Advisory;

public sealed record ResidueCandidate(string Path, string FolderName, long SizeBytes);

/// <summary>
/// 卸载残留检测（C 级，仅展示不删除）：
/// 把 %AppData% / %LocalAppData% 下的顶层文件夹与注册表卸载列表交叉比对，
/// 找不到对应已安装程序的文件夹作为"疑似残留"提示给用户，由用户自行判断。
/// </summary>
public static class ResidueDetector
{
    /// <summary>系统与常见基础组件目录，永不提示为残留。</summary>
    private static readonly HashSet<string> Whitelist = new(StringComparer.OrdinalIgnoreCase)
    {
        "Microsoft", "Windows", "Packages", "Temp", "Programs", "Comms",
        "ConnectedDevicesPlatform", "D3DSCache", "PeerDistRepub", "PlaceholderTileLogoFolder",
        "Publishers", "CrashDumps", "VirtualStore", "History", "PenWorkspace",
        "IsolatedStorage", "Deployment", "Apps", "Application Data", "CEF",
        "NuGet", "npm-cache", "pip", "squirrel",
    };

    private static readonly EnumerationOptions SizeOptions = new()
    {
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.ReparsePoint,
        RecurseSubdirectories = true,
    };

    public static List<ResidueCandidate> Detect(CancellationToken ct = default)
    {
        var installed = GetInstalledProgramNames();
        var roots = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        };

        var candidates = new List<ResidueCandidate>();
        foreach (var root in roots.Where(Directory.Exists))
        {
            IEnumerable<string> dirs;
            try
            {
                dirs = Directory.EnumerateDirectories(root);
            }
            catch (Exception)
            {
                continue;
            }

            foreach (var dir in dirs)
            {
                ct.ThrowIfCancellationRequested();
                var name = Path.GetFileName(dir);
                if (Whitelist.Contains(name))
                    continue;
                if (MatchesInstalled(name, installed))
                    continue;
                candidates.Add(new ResidueCandidate(dir, name, GetDirectorySize(dir, ct)));
            }
        }
        return candidates.OrderByDescending(c => c.SizeBytes).ToList();
    }

    private static bool MatchesInstalled(string folderName, IReadOnlyCollection<string> installed)
    {
        var normalized = Normalize(folderName);
        if (normalized.Length < 3)
            return true; // 名字太短没法可靠比对，宁可不提示
        return installed.Any(p => p.Contains(normalized) || normalized.Contains(p));
    }

    private static string Normalize(string s) =>
        new string(s.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();

    /// <summary>从注册表卸载列表（HKLM 64/32 位 + HKCU）读取已安装程序名。</summary>
    private static HashSet<string> GetInstalledProgramNames()
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        var locations = new (RegistryKey Root, string Path)[]
        {
            (Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),
            (Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"),
            (Registry.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),
        };

        foreach (var (root, path) in locations)
        {
            try
            {
                using var key = root.OpenSubKey(path);
                if (key is null) continue;
                foreach (var subName in key.GetSubKeyNames())
                {
                    using var sub = key.OpenSubKey(subName);
                    if (sub?.GetValue("DisplayName") is string display && display.Length > 0)
                    {
                        var normalized = Normalize(display);
                        if (normalized.Length >= 3)
                            names.Add(normalized);
                    }
                    // 发布商名也算匹配依据（如 JetBrains 文件夹 vs "JetBrains Rider"）
                    if (sub?.GetValue("Publisher") is string publisher && publisher.Length > 0)
                    {
                        var normalized = Normalize(publisher);
                        if (normalized.Length >= 3)
                            names.Add(normalized);
                    }
                }
            }
            catch (Exception)
            {
                // 某个注册表位置读不了就跳过
            }
        }
        return names;
    }

    private static long GetDirectorySize(string dir, CancellationToken ct)
    {
        long size = 0;
        try
        {
            foreach (var fi in new DirectoryInfo(dir).EnumerateFiles("*", SizeOptions))
            {
                ct.ThrowIfCancellationRequested();
                try { size += fi.Length; } catch (Exception) { }
            }
        }
        catch (Exception) { }
        return size;
    }
}
