using WinSlim.Core;
using WinSlim.Core.Cleanup;
using WinSlim.Core.Logging;
using WinSlim.Core.Quarantine;
using WinSlim.Core.Rules;
using WinSlim.Core.Settings;

namespace WinSlim.App;

/// <summary>应用级单例服务。</summary>
public static class AppServices
{
    public static LogService Log { get; private set; } = null!;
    public static SettingsService SettingsStore { get; private set; } = null!;
    public static QuarantineService Quarantine { get; private set; } = null!;
    public static CleanupService Cleanup { get; private set; } = null!;
    public static PreviewService Preview { get; private set; } = null!;
    public static IReadOnlyList<CleanupRule> Rules { get; private set; } = null!;

    public static string Version =>
        typeof(AppServices).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

    public static void Initialize()
    {
        AppPaths.EnsureDirectories();
        Log = new LogService(AppPaths.LogDirectory);
        SettingsStore = new SettingsService(AppPaths.SettingsPath);
        Quarantine = new QuarantineService(AppPaths.QuarantineDbPath);
        Cleanup = new CleanupService(Quarantine, Log);
        Preview = new PreviewService();
        Rules = RuleEngine.LoadRules(AppPaths.RulesPath);
    }
}
