using CommunityToolkit.Mvvm.ComponentModel;

namespace WinSlim.App.ViewModels;

public sealed class AboutViewModel : ObservableObject
{
    public string ProductName => "WinSlim";

    public string Slogan => "安全、透明、可还原的 Windows 磁盘瘦身工具 —— 宁可少删，不可误删";

    public string VersionText => $"版本 v{AppServices.Version}";

    public string CopyrightText => $"Copyright © {DateTime.Now.Year} WinSlim 保留所有权利";

    public string DeveloperText => "开发者联系方式：Telegram @Dingjin2025";

    public string SafetyText =>
        "本软件采用三重保护机制：\n" +
        "  · 白名单规则制 —— 只清理规则库中确认安全的位置，绝不猜测删除\n" +
        "  · 隔离区 —— 删除即隔离，保留期内可一键还原，到期才物理删除\n" +
        "  · 默认 Dry-Run —— 先只读预览，经您确认后才执行清理";

    public string DisclaimerText =>
        "免责声明\n\n" +
        "1. 本软件按“现状”（AS IS）提供，不附带任何明示或暗示的担保，包括但不限于对适销性、" +
        "特定用途适用性及不侵权的担保。\n\n" +
        "2. 所有清理操作均需经您在预览界面确认后方会执行。您对勾选并确认清理的内容负有最终审查责任，" +
        "请在确认前仔细阅读每项规则的说明与影响提示。\n\n" +
        "3. 尽管本软件采用白名单规则、隔离区与系统还原点等多重保护机制，在任何情况下，" +
        "开发者均不对因使用或无法使用本软件而导致的任何数据丢失、系统异常、业务中断或其他直接、" +
        "间接、偶然、特殊及后果性损害承担责任。\n\n" +
        "4. 清空回收站、关闭休眠（hiberfil.sys）等通过系统 API 执行的操作不经过隔离区，" +
        "执行后无法通过本软件还原，界面中已对此类项目特别注明。\n\n" +
        "5. 重要数据请务必提前自行备份。继续使用本软件即表示您已阅读、理解并同意上述条款。";
}
