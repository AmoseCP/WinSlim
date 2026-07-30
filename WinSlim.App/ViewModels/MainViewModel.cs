using CommunityToolkit.Mvvm.ComponentModel;

namespace WinSlim.App.ViewModels;

/// <summary>切换到该页时需要刷新数据的页面实现此接口。</summary>
public interface IRefreshable
{
    void Refresh();
}

public sealed record PageItem(string Title, string Icon, object Content);

public partial class MainViewModel : ObservableObject
{
    public IReadOnlyList<PageItem> Pages { get; }

    [ObservableProperty]
    private PageItem _selectedPage;

    public string WindowTitle => $"WinSlim v{AppServices.Version} — 安全的磁盘瘦身工具";

    public string VersionText => $"v{AppServices.Version}";

    public MainViewModel()
    {
        Pages = new List<PageItem>
        {
            new("清理", "", new CleanupViewModel()),
            new("磁盘分析", "", new AnalyzerViewModel()),
            new("建议", "", new AdvisoryViewModel()),
            new("隔离区", "", new QuarantineViewModel()),
            new("设置", "", new SettingsViewModel()),
            new("日志", "", new LogsViewModel()),
            new("关于", "", new AboutViewModel()),
        };
        _selectedPage = Pages[0];
    }

    partial void OnSelectedPageChanged(PageItem value) =>
        (value.Content as IRefreshable)?.Refresh();
}
