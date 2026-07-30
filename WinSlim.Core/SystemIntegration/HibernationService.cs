using System.Diagnostics;

namespace WinSlim.Core.SystemIntegration;

/// <summary>休眠文件处理：通过 powercfg /h off 关闭休眠，绝不直接删 hiberfil.sys。</summary>
public static class HibernationService
{
    public static string HiberfilPath =>
        Path.Combine(Path.GetPathRoot(Environment.SystemDirectory)!, "hiberfil.sys");

    /// <summary>hiberfil.sys 的大小；不存在（休眠已关闭）则为 0。</summary>
    public static long GetHiberfilSize()
    {
        try
        {
            var fi = new FileInfo(HiberfilPath);
            return fi.Exists ? fi.Length : 0;
        }
        catch (Exception)
        {
            return 0;
        }
    }

    /// <summary>执行 powercfg /h off 关闭休眠（系统会自行删除 hiberfil.sys）。</summary>
    public static bool Disable(out string error)
    {
        error = "";
        try
        {
            var psi = new ProcessStartInfo("powercfg", "/hibernate off")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
            };
            using var process = Process.Start(psi);
            if (process is null)
            {
                error = "无法启动 powercfg";
                return false;
            }
            process.WaitForExit(30_000);
            if (process.ExitCode != 0)
            {
                error = $"powercfg 返回 {process.ExitCode}: {process.StandardError.ReadToEnd().Trim()}";
                return false;
            }
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }
}
