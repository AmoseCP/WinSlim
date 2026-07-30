namespace WinSlim.Core.Logging;

/// <summary>简单的按天滚动文件日志。所有清理动作必须留痕。</summary>
public sealed class LogService
{
    private readonly string _logDirectory;
    private readonly object _lock = new();

    public LogService(string logDirectory)
    {
        _logDirectory = logDirectory;
        Directory.CreateDirectory(logDirectory);
    }

    public string CurrentLogPath =>
        Path.Combine(_logDirectory, $"winslim-{DateTime.Now:yyyyMMdd}.log");

    public void Info(string message) => WriteLine("INFO", message);
    public void Warn(string message) => WriteLine("WARN", message);
    public void Error(string message) => WriteLine("ERROR", message);

    private void WriteLine(string level, string message)
    {
        var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{level}] {message}{Environment.NewLine}";
        lock (_lock)
        {
            try
            {
                File.AppendAllText(CurrentLogPath, line);
            }
            catch (Exception)
            {
                // 日志写入失败不能中断清理流程
            }
        }
    }

    /// <summary>日志文件列表，最新的在前。</summary>
    public IReadOnlyList<string> GetLogFiles()
    {
        try
        {
            return Directory.EnumerateFiles(_logDirectory, "winslim-*.log")
                .OrderByDescending(f => f, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch (Exception)
        {
            return Array.Empty<string>();
        }
    }

    public string ReadLogFile(string path)
    {
        try
        {
            lock (_lock)
            {
                return File.ReadAllText(path);
            }
        }
        catch (Exception ex)
        {
            return $"读取日志失败: {ex.Message}";
        }
    }
}
