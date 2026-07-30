using System.Runtime.InteropServices;

namespace WinSlim.Core.SystemIntegration;

/// <summary>回收站查询与清空（Shell API，不经过隔离区）。</summary>
public static class RecycleBinService
{
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct SHQUERYRBINFO
    {
        public int cbSize;
        public long i64Size;
        public long i64NumItems;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHQueryRecycleBinW(string? pszRootPath, ref SHQUERYRBINFO pSHQueryRBInfo);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHEmptyRecycleBinW(IntPtr hwnd, string? pszRootPath, uint dwFlags);

    private const uint SHERB_NOCONFIRMATION = 0x1;
    private const uint SHERB_NOPROGRESSUI = 0x2;
    private const uint SHERB_NOSOUND = 0x4;

    /// <summary>查询所有磁盘回收站占用的字节数与文件数。</summary>
    public static (long Bytes, long Items) Query()
    {
        var info = new SHQUERYRBINFO { cbSize = Marshal.SizeOf<SHQUERYRBINFO>() };
        int hr = SHQueryRecycleBinW(null, ref info);
        return hr == 0 ? (info.i64Size, info.i64NumItems) : (0, 0);
    }

    /// <summary>清空所有磁盘的回收站。返回是否成功（回收站已空也视为成功）。</summary>
    public static bool Empty()
    {
        int hr = SHEmptyRecycleBinW(IntPtr.Zero, null,
            SHERB_NOCONFIRMATION | SHERB_NOPROGRESSUI | SHERB_NOSOUND);
        // S_OK 或 E_UNEXPECTED（已经是空的）都算成功
        return hr == 0 || hr == unchecked((int)0x8000FFFF);
    }
}
