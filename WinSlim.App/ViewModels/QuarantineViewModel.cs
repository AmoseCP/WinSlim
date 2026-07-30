using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinSlim.Core.Quarantine;
using WinSlim.Core.Utils;

namespace WinSlim.App.ViewModels;

public sealed record QuarantineRow(QuarantineEntry Entry)
{
    public long Id => Entry.Id;
    public string OriginalPath => Entry.OriginalPath;
    public string SizeText => ByteFormatter.Format(Entry.SizeBytes);
    public string QuarantinedAtText => Entry.QuarantinedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
    public string RuleId => Entry.RuleId;
}

public partial class QuarantineViewModel : ObservableObject, IRefreshable
{
    public ObservableCollection<QuarantineRow> Entries { get; } = new();

    [ObservableProperty]
    private string _searchText = "";

    [ObservableProperty]
    private string _summaryText = "";

    [ObservableProperty]
    private bool _isBusy;

    partial void OnSearchTextChanged(string value) => Refresh();

    public void Refresh()
    {
        try
        {
            Entries.Clear();
            foreach (var entry in AppServices.Quarantine.GetActiveEntries(
                         string.IsNullOrWhiteSpace(SearchText) ? null : SearchText))
                Entries.Add(new QuarantineRow(entry));

            var retention = AppServices.SettingsStore.Load().QuarantineRetentionDays;
            SummaryText = $"隔离区共 {Entries.Count} 项，占用 " +
                          $"{ByteFormatter.Format(Entries.Sum(e => e.Entry.SizeBytes))}。" +
                          $"保留 {retention} 天后自动物理删除。";
        }
        catch (Exception ex)
        {
            SummaryText = $"读取隔离区失败: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task RestoreAsync(QuarantineRow row)
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            var restored = await Task.Run(() => AppServices.Quarantine.Restore(row.Id));
            AppServices.Log.Info($"还原 {row.OriginalPath} <- 隔离区");
            if (!string.Equals(restored, row.OriginalPath, StringComparison.OrdinalIgnoreCase))
                MessageBox.Show($"原位置已有同名文件，已还原到:\n{restored}", "还原完成",
                    MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            AppServices.Log.Error($"还原失败 {row.OriginalPath}: {ex.Message}");
            MessageBox.Show($"还原失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            IsBusy = false;
            Refresh();
        }
    }

    [RelayCommand]
    private async Task RestoreAllAsync()
    {
        if (IsBusy || Entries.Count == 0) return;
        if (MessageBox.Show($"将把当前列出的 {Entries.Count} 项全部还原到原位置。确认？",
                "一键还原", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        IsBusy = true;
        int ok = 0, failed = 0;
        try
        {
            await Task.Run(() =>
            {
                foreach (var row in Entries.ToList())
                {
                    try
                    {
                        AppServices.Quarantine.Restore(row.Id);
                        ok++;
                    }
                    catch (Exception ex)
                    {
                        failed++;
                        AppServices.Log.Error($"还原失败 {row.OriginalPath}: {ex.Message}");
                    }
                }
            });
            AppServices.Log.Info($"一键还原完成: 成功 {ok} 项, 失败 {failed} 项");
            MessageBox.Show($"还原完成：成功 {ok} 项，失败 {failed} 项。", "一键还原",
                MessageBoxButton.OK, failed == 0 ? MessageBoxImage.Information : MessageBoxImage.Warning);
        }
        finally
        {
            IsBusy = false;
            Refresh();
        }
    }

    [RelayCommand]
    private async Task PurgeExpiredAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            var retention = AppServices.SettingsStore.Load().QuarantineRetentionDays;
            var (count, bytes) = await Task.Run(() => AppServices.Quarantine.PurgeExpired(retention));
            AppServices.Log.Info($"清理过期隔离项: {count} 项, {ByteFormatter.Format(bytes)}");
            MessageBox.Show($"已物理删除 {count} 个过期项，释放 {ByteFormatter.Format(bytes)}。",
                "清理过期项", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        finally
        {
            IsBusy = false;
            Refresh();
        }
    }

    [RelayCommand]
    private async Task PurgeAllAsync()
    {
        if (IsBusy || Entries.Count == 0) return;
        if (MessageBox.Show(
                "将物理删除隔离区中的全部文件，删除后无法再还原！\n确定要清空隔离区吗？",
                "清空隔离区", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        IsBusy = true;
        try
        {
            var (count, bytes) = await Task.Run(() => AppServices.Quarantine.PurgeAll());
            AppServices.Log.Info($"手动清空隔离区: {count} 项, {ByteFormatter.Format(bytes)}");
            MessageBox.Show($"已删除 {count} 项，释放 {ByteFormatter.Format(bytes)}。",
                "清空隔离区", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        finally
        {
            IsBusy = false;
            Refresh();
        }
    }
}
