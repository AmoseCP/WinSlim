using System.Runtime.InteropServices;

namespace WinSlim.Core.SystemIntegration;

/// <summary>执行 B 级及以上清理前创建系统还原点。</summary>
public static class RestorePointService
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct RESTOREPOINTINFO
    {
        public int dwEventType;
        public int dwRestorePtType;
        public long llSequenceNumber;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string szDescription;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct STATEMGRSTATUS
    {
        public int nStatus;
        public long llSequenceNumber;
    }

    [DllImport("srclient.dll", CharSet = CharSet.Unicode)]
    private static extern bool SRSetRestorePointW(ref RESTOREPOINTINFO pRestorePtSpec, out STATEMGRSTATUS pSMgrStatus);

    private const int BEGIN_SYSTEM_CHANGE = 100;
    private const int END_SYSTEM_CHANGE = 101;
    private const int MODIFY_SETTINGS = 12;

    /// <summary>
    /// 创建系统还原点。失败时返回 false 并给出原因（调用方必须警告用户并要求二次确认）。
    /// 注意：系统保护未开启、或 24 小时内已创建过还原点时会失败。
    /// </summary>
    public static bool TryCreate(string description, out string error)
    {
        error = "";
        try
        {
            var info = new RESTOREPOINTINFO
            {
                dwEventType = BEGIN_SYSTEM_CHANGE,
                dwRestorePtType = MODIFY_SETTINGS,
                llSequenceNumber = 0,
                szDescription = description,
            };
            if (!SRSetRestorePointW(ref info, out var status))
            {
                error = $"SRSetRestorePoint 失败 (win32 错误码 {status.nStatus})。" +
                        "可能原因：系统保护未开启，或 24 小时内已创建过还原点。";
                return false;
            }

            var end = new RESTOREPOINTINFO
            {
                dwEventType = END_SYSTEM_CHANGE,
                dwRestorePtType = MODIFY_SETTINGS,
                llSequenceNumber = status.llSequenceNumber,
                szDescription = description,
            };
            SRSetRestorePointW(ref end, out _);
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }
}
