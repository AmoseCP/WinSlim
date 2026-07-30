using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinSlim.Core.Advisory;
using WinSlim.Core.Utils;

namespace WinSlim.App.ViewModels;

public sealed record ResidueRow(string Path, string FolderName, long SizeBytes)
{
    public string SizeText => ByteFormatter.Format(SizeBytes);
}

public sealed class DuplicateGroupRow
{
    public required string Header { get; init; }
    public required IReadOnlyList<string> Paths { get; init; }
}

/// <summary>
/// C 级功能页：只展示、只解释，绝不提供一键删除。
/// 用户看清楚后自行到资源管理器处理。
/// </summary>
public partial class AdvisoryViewModel : ObservableObject
{
    private CancellationTokenSource? _dupCts;

    public ObservableCollection<ResidueRow> Residues { get; } = new();
    public ObservableCollection<DuplicateGroupRow> DuplicateGroups { get; } = new();

    public IReadOnlyList<int> MinSizeOptionsMb { get; } = new[] { 10, 50, 100, 500 };

    [ObservableProperty]
    private bool _isResidueScanning;

    [ObservableProperty]
    private string _residueStatus = "与注册表已安装程序列表交叉比对 AppData 文件夹，找出疑似卸载残留。仅提示，不会删除。";

    [ObservableProperty]
    private bool _isDuplicateScanning;

    [ObservableProperty]
    private string _duplicateStatus = "选择一个文件夹，按内容哈希找出完全相同的重复文件。仅展示分组结果。";

    [ObservableProperty]
    private string _duplicateFolder = "";

    [ObservableProperty]
    private int _minSizeMb = 50;

    [RelayCommand]
    private async Task ScanResiduesAsync()
    {
        if (IsResidueScanning) return;
        IsResidueScanning = true;
        Residues.Clear();
        ResidueStatus = "正在比对注册表卸载列表与 AppData 文件夹…";
        try
        {
            var candidates = await Task.Run(() => ResidueDetector.Detect());
            foreach (var c in candidates)
                Residues.Add(new ResidueRow(c.Path, c.FolderName, c.SizeBytes));
            ResidueStatus = candidates.Count == 0
                ? "没有发现疑似卸载残留。"
                : $"发现 {candidates.Count} 个在已安装程序中找不到对应项的文件夹，共 " +
                  $"{ByteFormatter.Format(candidates.Sum(c => c.SizeBytes))}。" +
                  "请人工确认后自行处理——其中可能包含便携软件或已卸载软件想保留的用户数据。";
        }
        catch (Exception ex)
        {
            ResidueStatus = $"检测失败: {ex.Message}";
        }
        finally
        {
            IsResidueScanning = false;
        }
    }

    [RelayCommand]
    private void PickDuplicateFolder()
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "选择要查找重复文件的文件夹" };
        if (dialog.ShowDialog() == true)
            DuplicateFolder = dialog.FolderName;
    }

    [RelayCommand]
    private async Task FindDuplicatesAsync()
    {
        if (IsDuplicateScanning) return;
        if (!Directory.Exists(DuplicateFolder))
        {
            DuplicateStatus = "请先选择一个存在的文件夹。";
            return;
        }
        IsDuplicateScanning = true;
        DuplicateGroups.Clear();
        _dupCts = new CancellationTokenSource();
        try
        {
            var progress = new Progress<string>(s => DuplicateStatus = s);
            var groups = await Task.Run(() => DuplicateFinder.Find(
                DuplicateFolder, (long)MinSizeMb * 1024 * 1024, progress, _dupCts.Token));

            foreach (var g in groups)
            {
                DuplicateGroups.Add(new DuplicateGroupRow
                {
                    Header = $"{g.Paths.Count} 个相同文件 × {ByteFormatter.Format(g.FileSizeBytes)}" +
                             $"（可省 {ByteFormatter.Format(g.WastedBytes)}）",
                    Paths = g.Paths,
                });
            }
            DuplicateStatus = groups.Count == 0
                ? $"未发现大于 {MinSizeMb}MB 的重复文件。"
                : $"发现 {groups.Count} 组重复文件，最多可省 {ByteFormatter.Format(groups.Sum(g => g.WastedBytes))}。" +
                  "请自行决定保留哪份（v1 不提供删除）。";
        }
        catch (OperationCanceledException)
        {
            DuplicateStatus = "查找已取消。";
        }
        catch (Exception ex)
        {
            DuplicateStatus = $"查找失败: {ex.Message}";
        }
        finally
        {
            IsDuplicateScanning = false;
            _dupCts = null;
        }
    }

    [RelayCommand]
    private void CancelDuplicates() => _dupCts?.Cancel();
}
