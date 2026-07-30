namespace WinSlim.Core;

/// <summary>应用数据的统一存放位置（%ProgramData%\WinSlim）。</summary>
public static class AppPaths
{
    public static string DataRoot { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "WinSlim");

    public static string QuarantineDbPath => Path.Combine(DataRoot, "quarantine.db");
    public static string SettingsPath => Path.Combine(DataRoot, "settings.json");
    public static string LogDirectory => Path.Combine(DataRoot, "logs");

    /// <summary>随程序分发的规则库文件（可独立替换更新）。</summary>
    public static string RulesPath => Path.Combine(AppContext.BaseDirectory, "Rules", "rules.json");

    public static void EnsureDirectories()
    {
        Directory.CreateDirectory(DataRoot);
        Directory.CreateDirectory(LogDirectory);
    }
}
