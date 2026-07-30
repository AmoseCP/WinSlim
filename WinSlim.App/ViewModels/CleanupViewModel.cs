using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text;
using System.Windows;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinSlim.Core.Rules;
using WinSlim.Core.Settings;
using WinSlim.Core.SystemIntegration;
using WinSlim.Core.Utils;

namespace WinSlim.App.ViewModels;

public partial class RuleItemViewModel : ObservableObject
{
    private readonly Action _selectionChanged;
    public RuleScanResult Result { get; }

    public RuleItemViewModel(RuleScanResult result, Action selectionChanged)
    {
        Result = result;
        _selectionChanged = selectionChanged;
        // 三大安全原则之三：A 级默认勾选，B 级必须用户逐项确认
        _isSelected = result.Rule.Level == RuleLevel.A;
    }

    [ObservableProperty]
    private bool _isSelected;

    partial void OnIsSelectedChanged(bool value) => _selectionChanged();

    public string Name => Result.Rule.Name;
    public string LevelBadge => Result.Rule.Level.ToString();
    public string Description => Result.Rule.Description;
    public string Impact => Result.Rule.Impact;
    public string SizeText => ByteFormatter.Format(Result.TotalBytes);
    public int LevelSort => (int)Result.Rule.Level;

    public string LevelHeader => Result.Rule.Level switch
    {
        RuleLevel.A => "A 级 · 安全，可自动清理（默认勾选）",
        RuleLevel.B => "B 级 · 请逐项确认后再勾选",
        _ => "C 级 · 仅展示",
    };

    public string CountText => Result.IsSpecial
        ? "由系统 API 处理"
        : $"{Result.Files.Count} 个文件";

    public bool HasFiles => Result.Files.Count > 0;

    public IReadOnlyList<string> FileDisplayList =>
        Result.Files
            .OrderByDescending(f => f.SizeBytes)
            .Select(f => $"{ByteFormatter.Format(f.SizeBytes),10}    {f.Path}")
            .ToList();
}

public partial class CleanupViewModel : ObservableObject
{
    public ObservableCollection<RuleItemViewModel> Items { get; } = new();
    public ICollectionView ItemsView { get; }

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string _statusText = "点击“扫描”开始预览。扫描是只读的，不会删除任何文件。";

    [ObservableProperty]
    private string _selectionSummary = "";

    [ObservableProperty]
    private bool _hasResults;

    public CleanupViewModel()
    {
        ItemsView = CollectionViewSource.GetDefaultView(Items);
        ItemsView.GroupDescriptions.Add(new PropertyGroupDescription(nameof(RuleItemViewModel.LevelHeader)));
        ItemsView.SortDescriptions.Add(new SortDescription(nameof(RuleItemViewModel.LevelSort), ListSortDirection.Ascending));
    }

    private bool CanScan() => !IsBusy;

    [RelayCommand(CanExecute = nameof(CanScan))]
    private async Task ScanAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        StatusText = "正在扫描（Dry-Run，只读）…";
        Items.Clear();
        HasResults = false;
        try
        {
            var settings = AppServices.SettingsStore.Load();
            var enabledRules = AppServices.Rules
                .Where(r => SettingsService.IsRuleEnabled(settings, r) ||
                            // 禁用的规则不扫描；但 B 级"检测到才显示"的规则始终扫描，检出才列出
                            r.Level == RuleLevel.B && !settings.DisabledRuleIds.Contains(r.Id, StringComparer.OrdinalIgnoreCase))
                .ToList();

            var results = await AppServices.Preview.BuildAsync(enabledRules);
            foreach (var result in results.Where(r => r.TotalBytes > 0 || r.Files.Count > 0))
                Items.Add(new RuleItemViewModel(result, UpdateSelectionSummary));

            HasResults = Items.Count > 0;
            var total = Items.Sum(i => i.Result.TotalBytes);
            StatusText = Items.Count == 0
                ? "没有发现可清理的内容，磁盘很干净。"
                : $"扫描完成：{Items.Count} 类可清理项，共约 {ByteFormatter.Format(total)}。请核对下方列表后点击“清理选中项”。";
            UpdateSelectionSummary();
        }
        catch (Exception ex)
        {
            StatusText = $"扫描失败: {ex.Message}";
            AppServices.Log.Error($"预览扫描失败: {ex}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void UpdateSelectionSummary()
    {
        var selected = Items.Where(i => i.IsSelected).ToList();
        SelectionSummary = selected.Count == 0
            ? "未选中任何项"
            : $"已选 {selected.Count} 项，预计释放 {ByteFormatter.Format(selected.Sum(i => i.Result.TotalBytes))}";
        CleanCommand.NotifyCanExecuteChanged();
    }

    private bool CanClean() => !IsBusy && Items.Any(i => i.IsSelected);

    partial void OnIsBusyChanged(bool value)
    {
        ScanCommand.NotifyCanExecuteChanged();
        CleanCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanClean))]
    private async Task CleanAsync()
    {
        var selected = Items.Where(i => i.IsSelected).Select(i => i.Result).ToList();
        if (selected.Count == 0) return;

        var confirm = new StringBuilder();
        confirm.AppendLine("将清理以下项目：");
        foreach (var s in selected)
            confirm.AppendLine($"  · {s.Rule.Name}（{ByteFormatter.Format(s.TotalBytes)}）");
        confirm.AppendLine();
        confirm.AppendLine($"共约 {ByteFormatter.Format(selected.Sum(s => s.TotalBytes))}。");
        confirm.AppendLine("普通文件将移入隔离区，保留期内可在“隔离区”页一键还原。");
        confirm.Append("确认执行？");

        if (MessageBox.Show(confirm.ToString(), "确认清理", MessageBoxButton.YesNo,
                MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        IsBusy = true;
        try
        {
            // B 级及以上清理前自动创建系统还原点
            if (selected.Any(s => s.Rule.Level >= RuleLevel.B))
            {
                StatusText = "正在创建系统还原点…";
                var (ok, error) = await Task.Run(() =>
                {
                    bool success = RestorePointService.TryCreate("WinSlim 清理前还原点", out var err);
                    return (success, err);
                });
                if (ok)
                {
                    AppServices.Log.Info("已创建系统还原点");
                }
                else
                {
                    AppServices.Log.Warn($"创建系统还原点失败: {error}");
                    var proceed = MessageBox.Show(
                        $"系统还原点创建失败：\n{error}\n\n本次清理包含 B 级项目，没有还原点保护。仍要继续吗？",
                        "还原点创建失败", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                    if (proceed != MessageBoxResult.Yes)
                        return;
                }
            }

            StatusText = "正在清理…";
            var progress = new Progress<(int Done, int Total)>(p =>
                StatusText = $"正在清理… {p.Done}/{p.Total}");
            var report = await Task.Run(() => AppServices.Cleanup.Execute(selected, progress));

            var summary = new StringBuilder();
            summary.AppendLine($"清理完成，共释放 {ByteFormatter.Format(report.TotalFreedBytes)}。");
            summary.AppendLine($"移入隔离区 {report.TotalMoved} 项，跳过 {report.TotalSkipped} 项（被占用/无权限的文件会自动跳过）。");
            summary.Append("详细记录见“日志”页。");
            MessageBox.Show(summary.ToString(), "清理完成", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            AppServices.Log.Error($"清理执行失败: {ex}");
            MessageBox.Show($"清理过程出现错误: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            IsBusy = false;
        }

        await ScanAsync(); // 重新扫描刷新列表
    }
}
