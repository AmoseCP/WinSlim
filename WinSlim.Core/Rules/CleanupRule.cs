using System.Text.Json.Serialization;

namespace WinSlim.Core.Rules;

/// <summary>安全等级：A 可自动清理；B 需用户逐项确认；C 仅展示不清理。</summary>
public enum RuleLevel { A, B, C }

/// <summary>
/// 规则类型：Path 为常规文件路径规则；
/// RecycleBin / Hibernation 为特殊规则，由专用系统 API 处理（不走隔离区）。
/// </summary>
public enum RuleKind { Path, RecycleBin, Hibernation }

/// <summary>白名单清理规则。只有规则库中"已确认安全"的位置才会被扫描，绝不猜测删除。</summary>
public sealed class CleanupRule
{
    public required string Id { get; set; }

    /// <summary>规则显示名（中文）。</summary>
    public required string Name { get; set; }

    /// <summary>这是什么、为什么可以删。</summary>
    public string Description { get; set; } = "";

    /// <summary>删了有什么影响。</summary>
    public string Impact { get; set; } = "";

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public RuleLevel Level { get; set; } = RuleLevel.B;

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public RuleKind Kind { get; set; } = RuleKind.Path;

    /// <summary>目标目录模式。支持环境变量（%TEMP%）与目录段通配符（User Data\*\Cache）。</summary>
    public List<string> Paths { get; set; } = new();

    /// <summary>文件名匹配模式，默认全部。</summary>
    public List<string> FilePatterns { get; set; } = new() { "*" };

    /// <summary>排除模式（通配符，对完整路径匹配），命中则不清理。</summary>
    public List<string> ExcludePatterns { get; set; } = new();

    /// <summary>最小文件年龄（小时）。创建时间与修改时间都早于此年龄的文件才会命中，避免删到正在使用的文件。</summary>
    public int MinFileAgeHours { get; set; }

    /// <summary>是否递归扫描子目录。</summary>
    public bool Recursive { get; set; } = true;

    public bool EnabledByDefault { get; set; } = true;
}
