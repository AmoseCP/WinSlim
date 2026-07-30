using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using WinSlim.Core;
using WinSlim.Core.Rules;
using WinSlim.Core.Settings;

namespace WinSlim.App.ViewModels;

public partial class RuleToggleViewModel : ObservableObject
{
    private readonly Action _changed;
    public CleanupRule Rule { get; }

    public RuleToggleViewModel(CleanupRule rule, bool enabled, Action changed)
    {
        Rule = rule;
        _isEnabled = enabled;
        _changed = changed;
    }

    [ObservableProperty]
    private bool _isEnabled;

    partial void OnIsEnabledChanged(bool value) => _changed();

    public string Display => $"[{Rule.Level}] {Rule.Name}";
    public string Description => Rule.Description;
}

public partial class SettingsViewModel : ObservableObject, IRefreshable
{
    private bool _loading;

    public IReadOnlyList<int> RetentionOptions { get; } = new[] { 7, 14, 30 };
    public ObservableCollection<RuleToggleViewModel> RuleToggles { get; } = new();

    [ObservableProperty]
    private int _retentionDays = 14;

    public string StorageInfo =>
        $"数据目录: {AppPaths.DataRoot}\n" +
        $"隔离区位置: 各磁盘根目录下的 {Core.Quarantine.QuarantineService.RootFolderName}（隐藏文件夹，同盘移动不额外占空间）\n" +
        $"规则库文件: {AppPaths.RulesPath}（可独立替换更新）";

    public SettingsViewModel()
    {
        Refresh();
    }

    public void Refresh()
    {
        _loading = true;
        try
        {
            var settings = AppServices.SettingsStore.Load();
            RetentionDays = settings.QuarantineRetentionDays;
            RuleToggles.Clear();
            foreach (var rule in AppServices.Rules)
                RuleToggles.Add(new RuleToggleViewModel(
                    rule, SettingsService.IsRuleEnabled(settings, rule), Save));
        }
        finally
        {
            _loading = false;
        }
    }

    partial void OnRetentionDaysChanged(int value) => Save();

    private void Save()
    {
        if (_loading) return;
        var settings = new AppSettings { QuarantineRetentionDays = RetentionDays };
        foreach (var toggle in RuleToggles)
        {
            if (toggle.IsEnabled == toggle.Rule.EnabledByDefault)
                continue;
            if (toggle.IsEnabled)
                settings.EnabledRuleIds.Add(toggle.Rule.Id);
            else
                settings.DisabledRuleIds.Add(toggle.Rule.Id);
        }
        AppServices.SettingsStore.Save(settings);
        AppServices.Log.Info("设置已保存");
    }
}
