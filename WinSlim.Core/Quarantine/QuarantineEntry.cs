namespace WinSlim.Core.Quarantine;

public enum QuarantineState
{
    /// <summary>已登记但移动未确认（崩溃恢复用）。</summary>
    Pending = 0,
    /// <summary>在隔离区中，可还原。</summary>
    Active = 1,
    Restored = 2,
    Purged = 3,
}

public sealed record QuarantineEntry(
    long Id,
    string BatchId,
    string RuleId,
    string OriginalPath,
    string QuarantinePath,
    long SizeBytes,
    DateTime QuarantinedAtUtc,
    QuarantineState State);
