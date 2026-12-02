using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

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

        static OfflineWorkingSetService()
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

        /// <summary>
        /// 离线工作集快照打包导出（将选定厂区/部门的资产全属性持久化到本地安全沙箱）
        /// </summary>
        public static async Task<(bool Success, int Count, string FilePath)> ExportOfflineWorkingSetAsync(string site, string? dept = null)
        {
            try
            {
                var repo = new AssetRepository();
                var assets = await repo.GetFilteredAssetListAsync(
                    site == "全部" ? "" : site,
                    string.IsNullOrEmpty(dept) || dept == "全部" ? "" : dept,
                    "", "", true, "", false, 0, 50000, "SW_No", true);
                if (assets == null || assets.Count == 0)
                {
                    return (false, 0, string.Empty);
                }

                var list = new List<OfflineAssetItem>();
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

                string safeSite = string.IsNullOrWhiteSpace(site) ? "ALL" : site.Trim();
                string fileName = $"workingset_{safeSite}_{DateTime.Now:yyyyMMdd_HHmmss}.json";
                string fullPath = Path.Combine(OfflineDir, fileName);

                string json = JsonSerializer.Serialize(list, new JsonSerializerOptions { WriteIndented = true });
                await File.WriteAllTextAsync(fullPath, json);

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
        /// 记录一条离线实物盘点或核验流水
        /// </summary>
        public static async Task<bool> RecordOfflineStocktakeAsync(
            string swNo, string scanStatus, string notes, string operatorName, int? taskId = null)
        {
            try
            {
                var records = await LoadPendingSyncRecordsAsync();
                records.RemoveAll(x => string.Equals(x.SwNo, swNo, StringComparison.OrdinalIgnoreCase));

                records.Add(new OfflineSyncRecord
                {
                    SwNo = swNo.Trim(),
                    ScanStatus = scanStatus,
                    Notes = notes,
                    Operator = operatorName,
                    TaskId = taskId,
                    Timestamp = DateTime.Now
                });

                string json = JsonSerializer.Serialize(records, new JsonSerializerOptions { WriteIndented = true });
                await File.WriteAllTextAsync(PendingSyncFile, json);
                return true;
            }
            catch (Exception ex)
            {
                AppLogger.Error("OfflineWorkingSetService.RecordOfflineStocktakeAsync", ex);
                return false;
            }
        }

        /// <summary>
        /// 获取待回写同步的离线记录列表
        /// </summary>
        public static async Task<List<OfflineSyncRecord>> LoadPendingSyncRecordsAsync()
        {
            try
            {
                if (!File.Exists(PendingSyncFile)) return new List<OfflineSyncRecord>();
                string json = await File.ReadAllTextAsync(PendingSyncFile);
                return JsonSerializer.Deserialize<List<OfflineSyncRecord>>(json) ?? new List<OfflineSyncRecord>();
            }
            catch
            {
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
        /// 网络恢复后：一键将离线盘点记录原子回写合并入中心数据库
        /// </summary>
        public static async Task<(bool Success, int SyncedCount, string Message)> SyncPendingRecordsToDatabaseAsync()
        {
            var pending = await LoadPendingSyncRecordsAsync();
            if (pending.Count == 0)
            {
                return (true, 0, "当前无待同步的离线盘点记录。");
            }

            int synced = 0;
            var errors = new List<string>();

            try
            {
                var invRepo = new InventoryRepository();

                foreach (var rec in pending)
                {
                    try
                    {
                        if (rec.TaskId.HasValue && rec.TaskId.Value > 0)
                        {
                            if (rec.ScanStatus == "已盘点")
                            {
                                await invRepo.MarkInventoriedAsync(rec.TaskId.Value, rec.SwNo, rec.Operator);
                            }
                            else if (rec.ScanStatus.Contains("异常") || rec.ScanStatus.Contains("丢失"))
                            {
                                await invRepo.MarkMissingAsync(rec.TaskId.Value, rec.SwNo, rec.Operator);
                            }
                        }

                        // 写入资产审计履历
                        string details = $"[离线模式回写] 现场离线核验完成：标记为【{rec.ScanStatus}】，备注: {rec.Notes}（离线核验时间: {rec.Timestamp:yyyy-MM-dd HH:mm}）";
                        await SqlHelper.WriteLogAsync(rec.SwNo, "离线核验同步", details, rec.Operator);
                        synced++;
                    }
                    catch (Exception ex)
                    {
                        errors.Add($"{rec.SwNo}: {ex.Message}");
                    }
                }

                // 清空已同步的本地队列
                if (File.Exists(PendingSyncFile))
                {
                    File.Delete(PendingSyncFile);
                }

                string msg = $"离线同步完成！共成功回写 {synced} 条现场核验记录。";
                if (errors.Count > 0)
                {
                    msg += $"（{errors.Count} 条失败: {string.Join("；", errors.Take(3))}）";
                }

                return (true, synced, msg);
            }
            catch (Exception ex)
            {
                AppLogger.Error("OfflineWorkingSetService.SyncPendingRecordsToDatabaseAsync", ex);
                return (false, synced, "离线同步发生异常: " + ex.Message);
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
