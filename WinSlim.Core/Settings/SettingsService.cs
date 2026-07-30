using System.Text.Json;

namespace WinSlim.Core.Settings;

public sealed class AppSettings
{
    /// <summary>隔离区保留天数（7/14/30）。</summary>
    public int QuarantineRetentionDays { get; set; } = 14;

    /// <summary>用户手动禁用的规则 id（覆盖规则库的默认开关）。</summary>
    public List<string> DisabledRuleIds { get; set; } = new();

    /// <summary>用户手动启用的规则 id（覆盖规则库 enabledByDefault=false）。</summary>
    public List<string> EnabledRuleIds { get; set; } = new();
}

public sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _path;

    public SettingsService(string path)
    {
        _path = path;
    }

    public AppSettings Load()
    {
        try
        {
            if (File.Exists(_path))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_path)) ?? new AppSettings();
        }
        catch (Exception)
        {
            // 配置损坏则回退默认值
        }
        return new AppSettings();
    }

    public void Save(AppSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        File.WriteAllText(_path, JsonSerializer.Serialize(settings, JsonOptions));
    }

    /// <summary>结合规则默认值与用户覆盖，判断规则当前是否启用。</summary>
    public static bool IsRuleEnabled(AppSettings settings, Rules.CleanupRule rule)
    {
        if (settings.DisabledRuleIds.Contains(rule.Id, StringComparer.OrdinalIgnoreCase))
            return false;
        if (settings.EnabledRuleIds.Contains(rule.Id, StringComparer.OrdinalIgnoreCase))
            return true;
        return rule.EnabledByDefault;
    }
}
