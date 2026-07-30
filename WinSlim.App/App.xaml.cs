using System.Windows;
using WinSlim.Core.Utils;

namespace WinSlim.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            AppServices.Initialize();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"初始化失败，程序无法启动：\n{ex.Message}", "WinSlim",
                MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        AppServices.Log.Info($"WinSlim v{AppServices.Version} 启动");

        DispatcherUnhandledException += (_, args) =>
        {
            AppServices.Log.Error($"未处理异常: {args.Exception}");
            MessageBox.Show($"发生未处理的错误：\n{args.Exception.Message}\n\n详情见日志页。",
                "WinSlim", MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
        };

        // 启动时后台清理过期隔离项（到期自动物理删除）
        Task.Run(() =>
        {
            try
            {
                var retention = AppServices.SettingsStore.Load().QuarantineRetentionDays;
                var (count, bytes) = AppServices.Quarantine.PurgeExpired(retention);
                if (count > 0)
                    AppServices.Log.Info(
                        $"启动时清理过期隔离项: {count} 项, 释放 {ByteFormatter.Format(bytes)}");
            }
            catch (Exception ex)
            {
                AppServices.Log.Error($"过期隔离项清理失败: {ex.Message}");
            }
        });
    }
}
