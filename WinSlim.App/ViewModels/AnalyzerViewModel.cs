using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinSlim.App.Controls;
using WinSlim.Core.Analysis;
using WinSlim.Core.Utils;

namespace WinSlim.App.ViewModels;

public sealed record LargeFileRow(string Path, long SizeBytes, DateTime LastWriteTime)
{
    public string SizeText => ByteFormatter.Format(SizeBytes);
}

public partial class AnalyzerViewModel : ObservableObject
{
    private CancellationTokenSource? _cts;

    public ObservableCollection<string> Drives { get; } = new();
    public ObservableCollection<FolderNode> RootNodes { get; } = new();
    public ObservableCollection<LargeFileRow> LargeFiles { get; } = new();

    [ObservableProperty]
    private string? _selectedDrive;

    [ObservableProperty]
    private bool _isScanning;

    [ObservableProperty]
    private string _statusText = "选择磁盘后点击“扫描”。分析是完全只读的，不会改动任何文件。";

    [ObservableProperty]
    private IReadOnlyList<TreeMapItem>? _treeMapItems;

    [ObservableProperty]
    private string _treeMapTitle = "";

    public AnalyzerViewModel()
    {
        foreach (var drive in DriveInfo.GetDrives()
                     .Where(d => d is { DriveType: DriveType.Fixed, IsReady: true }))
            Drives.Add(drive.Name);
        SelectedDrive = Drives.FirstOrDefault();
    }

    [RelayCommand]
    private async Task ScanAsync()
    {
        if (IsScanning || SelectedDrive is null) return;
        IsScanning = true;
        RootNodes.Clear();
        LargeFiles.Clear();
        TreeMapItems = null;
        _cts = new CancellationTokenSource();
        try
        {
            var scanner = new DiskScanner();
            var progress = new Progress<long>(n => StatusText = $"正在扫描… 已统计 {n:N0} 个文件");
            var result = await scanner.ScanAsync(SelectedDrive, progress, _cts.Token);

            RootNodes.Add(result.Root);
            foreach (var file in result.LargeFiles)
                LargeFiles.Add(new LargeFileRow(file.Path, file.SizeBytes, file.LastWriteTime));

            ShowTreeMapFor(result.Root);
            StatusText = $"扫描完成：{ByteFormatter.Format(result.Root.SizeBytes)}，" +
                         $"{result.Root.FileCount:N0} 个文件，耗时 {result.Elapsed.TotalSeconds:0.#} 秒" +
                         (result.ErrorCount > 0 ? $"（{result.ErrorCount} 个目录无权限，已跳过）" : "");
        }
        catch (OperationCanceledException)
        {
            StatusText = "扫描已取消。";
        }
        catch (Exception ex)
        {
            StatusText = $"扫描失败: {ex.Message}";
            AppServices.Log.Error($"磁盘扫描失败: {ex}");
        }
        finally
        {
            IsScanning = false;
            _cts = null;
        }
    }

    [RelayCommand]
    private void CancelScan() => _cts?.Cancel();

    /// <summary>树中选中/TreeMap 双击下钻时刷新 TreeMap。</summary>
    public void ShowTreeMapFor(FolderNode node)
    {
        var items = node.Children
            .Select(c => new TreeMapItem(c.Name, c.SizeBytes, c))
            .ToList();
        long directFiles = node.SizeBytes - node.Children.Sum(c => c.SizeBytes);
        if (directFiles > 0)
            items.Add(new TreeMapItem("（本级文件）", directFiles, null));
        TreeMapItems = items;
        TreeMapTitle = $"{node.FullPath} — {ByteFormatter.Format(node.SizeBytes)}（双击矩形可下钻）";
    }
}
