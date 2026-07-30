namespace WinSlim.Tests;

/// <summary>每个测试一个独立临时目录，测试结束自动清理。</summary>
public sealed class TempDir : IDisposable
{
    public string Path { get; }

    public TempDir()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "WinSlimTests",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string CreateFile(string relativePath, string content = "test",
        DateTime? lastWriteUtc = null, DateTime? creationUtc = null)
    {
        var full = System.IO.Path.Combine(Path, relativePath);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(full)!);
        File.WriteAllText(full, content);
        if (creationUtc is not null)
            File.SetCreationTimeUtc(full, creationUtc.Value);
        if (lastWriteUtc is not null)
            File.SetLastWriteTimeUtc(full, lastWriteUtc.Value);
        return full;
    }

    public string Sub(string relativePath) => System.IO.Path.Combine(Path, relativePath);

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (Exception)
        {
            // 测试临时目录清不掉不影响结果
        }
    }
}
