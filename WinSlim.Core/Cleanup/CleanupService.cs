using WinSlim.Core.Logging;
using WinSlim.Core.Quarantine;
using WinSlim.Core.Rules;
using WinSlim.Core.SystemIntegration;
using WinSlim.Core.Utils;

namespace WinSlim.Core.Cleanup;

/// <summary>
/// 清理执行器。输入必须是 PreviewService 产出并经用户确认的扫描结果。
/// 常规文件一律移入隔离区（绝不直接删除）；单个文件失败只记录跳过，不中断整体流程。
/// </summary>
public sealed class CleanupService
{
    private readonly QuarantineService _quarantine;
    private readonly LogService _log;

    public CleanupService(QuarantineService quarantine, LogService log)
    {
        _quarantine = quarantine;
        _log = log;
    }

    public CleanupReport Execute(
        IReadOnlyList<RuleScanResult> confirmedSelections,
        IProgress<(int Done, int Total)>? progress = null,
        CancellationToken ct = default)
    {
        var batchId = $"{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..6]}";
        var report = new CleanupReport { BatchId = batchId };
        int total = confirmedSelections.Sum(s => s.IsSpecial ? 1 : s.Files.Count);
        int done = 0;

        _log.Info($"===== 开始清理 批次 {batchId}，共 {confirmedSelections.Count} 条规则 =====");

        foreach (var selection in confirmedSelections)
        {
            ct.ThrowIfCancellationRequested();
            var result = new RuleCleanupResult
            {
                RuleId = selection.Rule.Id,
                RuleName = selection.Rule.Name,
            };
            report.Results.Add(result);

            switch (selection.Rule.Kind)
            {
                case RuleKind.RecycleBin:
                    ExecuteRecycleBin(result);
                    progress?.Report((++done, total));
                    break;
                case RuleKind.Hibernation:
                    ExecuteHibernation(result);
                    progress?.Report((++done, total));
                    break;
                default:
                    foreach (var file in selection.Files)
                    {
                        ct.ThrowIfCancellationRequested();
                        QuarantineOne(file, selection.Rule.Id, batchId, result);
                        progress?.Report((++done, total));
                    }
                    break;
            }

            _log.Info($"[{selection.Rule.Id}] {result.RuleName}: 清理 {result.MovedCount} 项，" +
                      $"释放 {ByteFormatter.Format(result.FreedBytes)}，跳过 {result.Skipped.Count} 项" +
                      (result.Note is null ? "" : $"（{result.Note}）"));
        }

        _log.Info($"===== 清理完成 批次 {batchId}：共释放 {ByteFormatter.Format(report.TotalFreedBytes)}，" +
                  $"移入隔离区 {report.TotalMoved} 项，跳过 {report.TotalSkipped} 项 =====");
        return report;
    }

    private void QuarantineOne(FileHit file, string ruleId, string batchId, RuleCleanupResult result)
    {
        try
        {
            var entry = _quarantine.Quarantine(file.Path, ruleId, batchId);
            result.MovedCount++;
            result.FreedBytes += entry.SizeBytes;
        }
        catch (FileNotFoundException)
        {
            // 预览之后文件已消失，不算错误
        }
        catch (DirectoryNotFoundException) { }
        catch (IOException ex)
        {
            result.Skipped.Add(new SkippedFile(file.Path, $"文件被占用或 IO 失败: {ex.Message}"));
            _log.Warn($"跳过(占用) {file.Path}: {ex.Message}");
        }
        catch (UnauthorizedAccessException ex)
        {
            result.Skipped.Add(new SkippedFile(file.Path, $"权限不足: {ex.Message}"));
            _log.Warn($"跳过(权限) {file.Path}: {ex.Message}");
        }
        catch (Exception ex)
        {
            result.Skipped.Add(new SkippedFile(file.Path, ex.Message));
            _log.Warn($"跳过 {file.Path}: {ex.Message}");
        }
    }

    private void ExecuteRecycleBin(RuleCleanupResult result)
    {
        var (bytes, items) = RecycleBinService.Query();
        if (RecycleBinService.Empty())
        {
            result.MovedCount = (int)Math.Min(items, int.MaxValue);
            result.FreedBytes = bytes;
            result.Note = "已通过系统 API 清空，不经过隔离区";
        }
        else
        {
            result.Skipped.Add(new SkippedFile("回收站", "系统 API 清空失败"));
            _log.Warn("回收站清空失败");
        }
    }

    private void ExecuteHibernation(RuleCleanupResult result)
    {
        long size = HibernationService.GetHiberfilSize();
        if (size == 0)
        {
            result.Note = "休眠已处于关闭状态";
            return;
        }
        if (HibernationService.Disable(out var error))
        {
            result.MovedCount = 1;
            result.FreedBytes = size;
            result.Note = "已执行 powercfg /h off，可用 powercfg /h on 恢复";
        }
        else
        {
            result.Skipped.Add(new SkippedFile(HibernationService.HiberfilPath, $"关闭休眠失败: {error}"));
            _log.Warn($"关闭休眠失败: {error}");
        }
    }
}
