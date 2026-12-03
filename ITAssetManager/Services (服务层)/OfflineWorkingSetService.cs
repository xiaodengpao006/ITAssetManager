using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace ITAssetManager
{
    /// <summary>
    /// 全球企业级便携离线作业包与断网重连同步中枢 (Offline Working Set & Reconnect Sync)
    /// 攻克地下室机房、电磁屏蔽保密区与新建无网厂区的现场盘点与资产核验断网痛点。
    /// </summary>
    public static class OfflineWorkingSetService
    {
        private static readonly string OfflineDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ITAssetManager", "Offline");

        private static readonly string PendingSyncFile = Path.Combine(OfflineDir, "pending_sync.json");
        private static readonly SemaphoreSlim _ioLock = new(1, 1);
        private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

        static OfflineWorkingSetService()
        {
            EnsureOfflineDir();
        }

        private static void EnsureOfflineDir()
        {
            try
            {
                if (!Directory.Exists(OfflineDir))
                {
                    Directory.CreateDirectory(OfflineDir);
                }
            }
            catch { }
        }

        /// <summary>原子写文件（写临时文件后覆盖移动，避免断电或并发导致 JSON 截断损坏）</summary>
        private static async Task WriteFileAtomicallyAsync(string targetPath, string content)
        {
            EnsureOfflineDir();
            string tmpPath = targetPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                await File.WriteAllTextAsync(tmpPath, content);
                File.Move(tmpPath, targetPath, overwrite: true);
            }
            catch
            {
                try { if (File.Exists(tmpPath)) File.Delete(tmpPath); } catch { }
                throw;
            }
        }

        /// <summary>
        /// 离线工作集快照打包导出（将选定厂区/部门的资产全属性持久化到本地安全沙箱）
        /// </summary>
        public static async Task<(bool Success, int Count, string FilePath)> ExportOfflineWorkingSetAsync(string site, string? dept = null)
        {
            try
            {
                var repo = new AssetRepository();
                string effectiveSite = !string.IsNullOrEmpty(CurrentUser.ScopedSite)
                    ? CurrentUser.ScopedSite!
                    : (site == "全部" ? "" : site);

                var assets = await repo.GetFilteredAssetListAsync(
                    effectiveSite,
                    string.IsNullOrEmpty(dept) || dept == "全部" ? "" : dept,
                    "", "", true, "", false, 0, 50000, "SW_No", true);
                if (assets == null || assets.Count == 0)
                {
                    return (false, 0, string.Empty);
                }

                var list = new List<OfflineAssetItem>(assets.Count);
                foreach (var a in assets)
                {
                    list.Add(new OfflineAssetItem
                    {
                        SwNo = a.SwNo,
                        AssetName = a.AssetName ?? "",
                        OwnerName = a.OwnerName ?? "",
                        Department = a.Department ?? "",
                        DeviceType = a.DeviceType ?? "",
                        Brand = a.Brand ?? "",
                        Model = a.Model ?? "",
                        HostSN = a.HostSN ?? "",
                        Status = a.Status ?? "",
                        IPAddress = a.IPAddress ?? "",
                        Floor = a.Floor ?? "",
                        ExportTime = DateTime.Now
                    });
                }

                string safeSite = InventoryScanParser.SanitizeFileSegment(string.IsNullOrWhiteSpace(effectiveSite) ? site : effectiveSite, "ALL");
                string fileName = $"workingset_{safeSite}_{DateTime.Now:yyyyMMdd_HHmmss}.json";
                string fullPath = Path.Combine(OfflineDir, fileName);

                string json = JsonSerializer.Serialize(list, JsonOpts);
                await _ioLock.WaitAsync();
                try
                {
                    await WriteFileAtomicallyAsync(fullPath, json);
                }
                finally
                {
                    _ioLock.Release();
                }

                return (true, list.Count, fullPath);
            }
            catch (Exception ex)
            {
                AppLogger.Error("OfflineWorkingSetService.ExportOfflineWorkingSetAsync", ex);
                return (false, 0, ex.Message);
            }
        }

        /// <summary>
        /// 加载本地最新离线快照
        /// </summary>
        public static async Task<List<OfflineAssetItem>> LoadLatestOfflineWorkingSetAsync()
        {
            try
            {
                if (!Directory.Exists(OfflineDir)) return new List<OfflineAssetItem>();

                var files = new DirectoryInfo(OfflineDir).GetFiles("workingset_*.json")
                    .OrderByDescending(f => f.LastWriteTimeUtc)
                    .ToList();

                if (files.Count == 0) return new List<OfflineAssetItem>();

                string json = await File.ReadAllTextAsync(files[0].FullName);
                return JsonSerializer.Deserialize<List<OfflineAssetItem>>(json) ?? new List<OfflineAssetItem>();
            }
            catch (Exception ex)
            {
                AppLogger.Error("OfflineWorkingSetService.LoadLatestOfflineWorkingSetAsync", ex);
                return new List<OfflineAssetItem>();
            }
        }

        /// <summary>
        /// 记录一条离线实物盘点或核验流水（按 TaskId + SwNo 去重，防止跨任务覆盖，使用文件锁与原子写）
        /// </summary>
        public static async Task<bool> RecordOfflineStocktakeAsync(
            string swNo, string scanStatus, string notes, string operatorName, int? taskId = null)
        {
            if (string.IsNullOrWhiteSpace(swNo)) return false;

            await _ioLock.WaitAsync();
            try
            {
                var records = await LoadPendingSyncRecordsCoreAsync();
                string cleanSw = swNo.Trim();
                records.RemoveAll(x =>
                    x.TaskId == taskId &&
                    string.Equals(x.SwNo, cleanSw, StringComparison.OrdinalIgnoreCase));

                records.Add(new OfflineSyncRecord
                {
                    SwNo = cleanSw,
                    ScanStatus = InventoryScanParser.NormalizeScanStatus(scanStatus),
                    Notes = notes ?? string.Empty,
                    Operator = string.IsNullOrWhiteSpace(operatorName) ? "IT运维" : operatorName.Trim(),
                    TaskId = taskId,
                    Timestamp = DateTime.Now
                });

                string json = JsonSerializer.Serialize(records, JsonOpts);
                await WriteFileAtomicallyAsync(PendingSyncFile, json);
                return true;
            }
            catch (Exception ex)
            {
                AppLogger.Error("OfflineWorkingSetService.RecordOfflineStocktakeAsync", ex);
                return false;
            }
            finally
            {
                _ioLock.Release();
            }
        }

        /// <summary>
        /// 获取待回写同步的离线记录列表
        /// </summary>
        public static async Task<List<OfflineSyncRecord>> LoadPendingSyncRecordsAsync()
        {
            await _ioLock.WaitAsync();
            try
            {
                return await LoadPendingSyncRecordsCoreAsync();
            }
            finally
            {
                _ioLock.Release();
            }
        }

        private static async Task<List<OfflineSyncRecord>> LoadPendingSyncRecordsCoreAsync()
        {
            try
            {
                if (!File.Exists(PendingSyncFile)) return new List<OfflineSyncRecord>();
                string json = await File.ReadAllTextAsync(PendingSyncFile);
                return JsonSerializer.Deserialize<List<OfflineSyncRecord>>(json) ?? new List<OfflineSyncRecord>();
            }
            catch (Exception ex)
            {
                AppLogger.Error("OfflineWorkingSetService.LoadPendingSyncRecordsCoreAsync", ex);
                return new List<OfflineSyncRecord>();
            }
        }

        /// <summary>
        /// 获取待同步记录总数
        /// </summary>
        public static async Task<int> GetPendingSyncCountAsync()
        {
            var list = await LoadPendingSyncRecordsAsync();
            return list.Count;
        }

        /// <summary>
        /// 过滤待同步队列并保留失败记录（纯函数辅助，便于单测验证部分失败不丢数据）
        /// </summary>
        public static List<OfflineSyncRecord> RetainFailedRecords(
            IReadOnlyList<OfflineSyncRecord> original,
            ISet<int> succeededIndices)
        {
            var remaining = new List<OfflineSyncRecord>();
            for (int i = 0; i < original.Count; i++)
            {
                if (!succeededIndices.Contains(i))
                {
                    remaining.Add(original[i]);
                }
            }
            return remaining;
        }

        /// <summary>
        /// 网络恢复后：将离线盘点记录回写中心数据库；失败记录严格保留在待同步队列，绝不丢失！
        /// </summary>
        public static async Task<(bool Success, int SyncedCount, string Message)> SyncPendingRecordsToDatabaseAsync()
        {
            CurrentUser.EnsureCanEdit("离线盘点记录同步");

            await _ioLock.WaitAsync();
            try
            {
                var pending = await LoadPendingSyncRecordsCoreAsync();
                if (pending.Count == 0)
                {
                    return (true, 0, "当前无待同步的离线盘点记录。");
                }

                int synced = 0;
                var succeededIndices = new HashSet<int>();
                var errors = new List<string>();
                var invRepo = new InventoryRepository();

                for (int i = 0; i < pending.Count; i++)
                {
                    var rec = pending[i];
                    try
                    {
                        bool dbApplied = true;
                        string? failureReason = null;

                        if (rec.TaskId.HasValue && rec.TaskId.Value > 0)
                        {
                            string normalized = InventoryScanParser.NormalizeScanStatus(rec.ScanStatus);
                            if (normalized == "已盘点" || normalized == "盘盈")
                            {
                                var scanRes = await invRepo.ScanAssetAsync(
                                    rec.TaskId.Value,
                                    rec.SwNo,
                                    rec.Operator,
                                    allowAutoProfit: true,
                                    forceOverwrite: false);

                                if (scanRes.Outcome is InventoryScanOutcome.TaskArchived or InventoryScanOutcome.TaskNotFound or InventoryScanOutcome.OutOfScope)
                                {
                                    dbApplied = false;
                                    failureReason = scanRes.Message ?? scanRes.Outcome.ToString();
                                }
                            }
                            else if (InventoryScanParser.IsMissingStatus(normalized))
                            {
                                dbApplied = await invRepo.MarkMissingAsync(rec.TaskId.Value, rec.SwNo, rec.Operator);
                                if (!dbApplied)
                                {
                                    failureReason = "任务已归档或资产不在清单内";
                                }
                            }
                        }

                        if (!dbApplied)
                        {
                            errors.Add($"{rec.SwNo}: {failureReason ?? "回写未生效"}");
                            continue;
                        }

                        string details = $"[离线模式回写] 现场离线核验完成：标记为【{rec.ScanStatus}】，备注: {rec.Notes}（离线核验时间: {rec.Timestamp:yyyy-MM-dd HH:mm}）";
                        await SqlHelper.WriteLogAsync(rec.SwNo, "离线核验同步", details, rec.Operator);
                        succeededIndices.Add(i);
                        synced++;
                    }
                    catch (Exception ex)
                    {
                        errors.Add($"{rec.SwNo}: {ex.Message}");
                    }
                }

                var remaining = RetainFailedRecords(pending, succeededIndices);
                if (remaining.Count == 0)
                {
                    if (File.Exists(PendingSyncFile))
                    {
                        File.Delete(PendingSyncFile);
                    }
                }
                else
                {
                    // 仅保留失败记录以便修复后重试，彻底杜绝部分失败清空队列导致的数据丢失
                    string json = JsonSerializer.Serialize(remaining, JsonOpts);
                    await WriteFileAtomicallyAsync(PendingSyncFile, json);
                }

                string msg = $"离线同步完成：成功回写 {synced} 条记录。";
                if (errors.Count > 0)
                {
                    msg += $"另有 {errors.Count} 条失败已保留待重试（{string.Join("；", errors.Take(3))}）";
                }

                return (errors.Count == 0, synced, msg);
            }
            catch (Exception ex)
            {
                AppLogger.Error("OfflineWorkingSetService.SyncPendingRecordsToDatabaseAsync", ex);
                return (false, 0, "离线同步发生异常: " + ex.Message);
            }
            finally
            {
                _ioLock.Release();
            }
        }
    }

    public class OfflineAssetItem
    {
        public string SwNo { get; set; } = string.Empty;
        public string AssetName { get; set; } = string.Empty;
        public string OwnerName { get; set; } = string.Empty;
        public string Department { get; set; } = string.Empty;
        public string DeviceType { get; set; } = string.Empty;
        public string Brand { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public string HostSN { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string IPAddress { get; set; } = string.Empty;
        public string Floor { get; set; } = string.Empty;
        public DateTime ExportTime { get; set; }
    }

    public class OfflineSyncRecord
    {
        public string SwNo { get; set; } = string.Empty;
        public string ScanStatus { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;
        public string Operator { get; set; } = string.Empty;
        public int? TaskId { get; set; }
        public DateTime Timestamp { get; set; }
    }
}
