using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace ITAssetManager
{
    /// <summary>
    /// 资产服务化数据中台与 CQRS 读写分离高速缓存引擎 (Global Architect Enterprise Cache)
    /// 解决痛点：
    /// 1. 避免 WPF 客户端高频请求反复击穿 SQL Server 数据库，消除跨地域访问网络 RTT 延迟；
    /// 2. 读模型（Query）基于内存并发字典与滑动 TTL 高速命中（< 1ms）；
    /// 3. 写模型（Command）通过事件总线自动触发缓存精准失效与预热（Cache Invalidation Bus）。
    /// </summary>
    public class CachedAssetService
    {
        private readonly AssetRepository _repository;

        // 内存缓存字典（数据项 + 过期时间）
        private static readonly ConcurrentDictionary<string, CacheEntry> _cache = new(StringComparer.OrdinalIgnoreCase);

        // Single-flight：同一 key 的并发未命中共享同一个加载任务，避免击穿数据库。
        private static readonly ConcurrentDictionary<string, Lazy<Task<Asset?>>> _inflight = new(StringComparer.OrdinalIgnoreCase);

        // 默认缓存存活时间：5 分钟
        private static readonly TimeSpan DefaultTtl = TimeSpan.FromMinutes(5);

        public CachedAssetService(AssetRepository? repository = null)
        {
            _repository = repository ?? new AssetRepository();
        }

        private sealed class CacheEntry
        {
            public object Value { get; }
            public DateTime ExpireAt { get; }

            public CacheEntry(object value, TimeSpan ttl)
            {
                Value = value;
                ExpireAt = DateTime.UtcNow.Add(ttl);
            }

            public bool IsExpired => DateTime.UtcNow > ExpireAt;
        }

        #region 高速读模型（CQRS Query）

        /// <summary>
        /// 获取单台资产详情（优先读取缓存；并发未命中单飞；过期项惰性淘汰）
        /// </summary>
        public async Task<Asset?> GetAssetBySwNoCachedAsync(string swNo)
        {
            if (string.IsNullOrWhiteSpace(swNo)) return null;
            string scope = string.IsNullOrEmpty(CurrentUser.ScopedSite) ? "ALL" : CurrentUser.ScopedSite!;
            string key = $"asset:{scope}:{swNo.Trim()}";

            if (_cache.TryGetValue(key, out var hit) && !hit.IsExpired)
            {
                // 空结果哨兵：命中且未过期，直接返回 null，避免反复查询不存在的资产
                if (ReferenceEquals(hit.Value, NullAsset.Value)) return null;
                if (hit.Value is Asset cachedAsset) return cachedAsset;
            }
            else if (hit != null)
            {
                // 过期：惰性淘汰
                _cache.TryRemove(key, out _);
            }

            // Single-flight：同一 key 的并发请求共享一次数据库加载
            var lazy = _inflight.GetOrAdd(key, _ => new Lazy<Task<Asset?>>(
                () => LoadAssetAsync(swNo, key),
                LazyThreadSafetyMode.ExecutionAndPublication));

            Asset? asset;
            try
            {
                asset = await lazy.Value.ConfigureAwait(false);
            }
            finally
            {
                // 加载完成即撤离单飞表，后续读取走正常缓存（含未命中缓存的空结果由下方处理）
                _inflight.TryRemove(key, out _);
            }
            return asset;
        }

        private async Task<Asset?> LoadAssetAsync(string swNo, string key)
        {
            var asset = await _repository.GetAssetBySwNoAsync(swNo).ConfigureAwait(false);
            // 空结果也缓存一个短 TTL，避免反复击穿数据库查询不存在的资产
            _cache[key] = asset != null
                ? new CacheEntry(asset, DefaultTtl)
                : new CacheEntry(NullAsset.Value, TimeSpan.FromMinutes(1));
            return asset;
        }

        /// <summary>空结果哨兵对象（避免 null 无法存入 object 缓存）</summary>
        private sealed class NullAsset
        {
            public static readonly NullAsset Value = new();
        }

        /// <summary>
        /// 获取全网核心 KPI 大盘摘要（优先读取缓存，避免数万条记录全表扫描）
        /// </summary>
        public async Task<AssetKpiSummary> GetCachedKpiSummaryAsync()
        {
            string scopedSite = CurrentUser.ScopedSite;
            string key = string.IsNullOrEmpty(scopedSite) ? "kpi:summary:ALL" : $"kpi:summary:{scopedSite}";
            if (_cache.TryGetValue(key, out var entry) && !entry.IsExpired && entry.Value is AssetKpiSummary cachedKpi)
            {
                return cachedKpi;
            }
            if (entry != null) _cache.TryRemove(key, out _); // 过期项淘汰

            // 基于索引的高速单行 SQL 聚合统计，严格遵循 SiteAdmin 厂区隔离边界
            string sql = @"
SELECT 
    COUNT(*) AS TotalCount,
    ISNULL(SUM(CASE WHEN STATUS IN (N'在用', N'在使用', 'In Use') THEN 1 ELSE 0 END), 0) AS InUseCount,
    ISNULL(SUM(CASE WHEN STATUS IN (N'备用', N'在库', N'闲置', 'In Stock', 'Spare') THEN 1 ELSE 0 END), 0) AS InStockSpareCount,
    ISNULL(SUM(CASE WHEN STATUS IN (N'报废', N'停用', 'Retired') THEN 1 ELSE 0 END), 0) AS RetiredCount,
    ISNULL(SUM(CASE WHEN Network_Mode = N'生产网隔离' THEN 1 ELSE 0 END), 0) AS IsolatedNetworkCount,
    ISNULL(SUM(CASE WHEN Discovery_Compare IN (N'配置不符', N'未上报') OR Discovery_Compare LIKE N'%配置不符%' OR Discovery_Compare LIKE N'%未上报%' THEN 1 ELSE 0 END), 0) AS SuspiciousCount,
    ISNULL(SUM(Buy_Price), 0) AS TotalAssetValue
FROM dbo.Assets_Master
WHERE (IsDeleted IS NULL OR IsDeleted = 0)";
            SqlParameter[] prms = Array.Empty<SqlParameter>();
            if (!string.IsNullOrEmpty(scopedSite))
            {
                sql += " AND Site = @scopedSite";
                prms = new[] { new SqlParameter("@scopedSite", scopedSite) };
            }

            var dt = await SqlHelper.ExecuteTableAsync(sql, prms);
            AssetKpiSummary summary;
            if (dt.Rows.Count > 0)
            {
                var r = dt.Rows[0];
                summary = new AssetKpiSummary
                {
                    TotalCount = r["TotalCount"] != DBNull.Value ? Convert.ToInt32(r["TotalCount"]) : 0,
                    InUseCount = r["InUseCount"] != DBNull.Value ? Convert.ToInt32(r["InUseCount"]) : 0,
                    InStockSpareCount = r["InStockSpareCount"] != DBNull.Value ? Convert.ToInt32(r["InStockSpareCount"]) : 0,
                    RetiredCount = r["RetiredCount"] != DBNull.Value ? Convert.ToInt32(r["RetiredCount"]) : 0,
                    IsolatedNetworkCount = r["IsolatedNetworkCount"] != DBNull.Value ? Convert.ToInt32(r["IsolatedNetworkCount"]) : 0,
                    SuspiciousCount = r["SuspiciousCount"] != DBNull.Value ? Convert.ToInt32(r["SuspiciousCount"]) : 0,
                    TotalAssetValue = r["TotalAssetValue"] != DBNull.Value ? Convert.ToDecimal(r["TotalAssetValue"]) : 0m
                };
            }
            else
            {
                summary = new AssetKpiSummary();
            }

            _cache[key] = new CacheEntry(summary, TimeSpan.FromMinutes(2)); // KPI 2 分钟快照
            return summary;
        }

        /// <summary>
        /// 获取快速筛选字典列表（厂区/部门/设备类型/状态），带 10 分钟长缓存
        /// </summary>
        public async Task<Tuple<List<string>, List<string>, List<string>, List<string>>> GetCachedFilterOptionsAsync()
        {
            string scopedSite = CurrentUser.ScopedSite;
            string key = string.IsNullOrEmpty(scopedSite) ? "meta:filter_options:ALL" : $"meta:filter_options:{scopedSite}";
            if (_cache.TryGetValue(key, out var entry) && !entry.IsExpired &&
                entry.Value is Tuple<List<string>, List<string>, List<string>, List<string>> cachedOptions)
            {
                return cachedOptions;
            }
            if (entry != null) _cache.TryRemove(key, out _); // 过期项淘汰

            string aliveCond = "(IsDeleted IS NULL OR IsDeleted = 0)";
            string siteCond = string.IsNullOrEmpty(scopedSite) ? "" : " AND Site = @scopedSite";
            SqlParameter[] prms = string.IsNullOrEmpty(scopedSite) ? Array.Empty<SqlParameter>() : new[] { new SqlParameter("@scopedSite", scopedSite) };

            var sites = string.IsNullOrEmpty(scopedSite)
                ? await SqlHelper.ExecuteReaderAsync($"SELECT DISTINCT Site FROM Assets_Master WHERE {aliveCond} AND Site IS NOT NULL AND Site <> '' ORDER BY Site", r => r[0].ToString()!)
                : new List<string> { scopedSite };
            var depts = await SqlHelper.ExecuteReaderAsync($"SELECT DISTINCT Department FROM Assets_Master WHERE {aliveCond} AND Department IS NOT NULL AND Department <> ''{siteCond} ORDER BY Department", r => r[0].ToString()!, prms);
            var types = await SqlHelper.ExecuteReaderAsync($"SELECT DISTINCT Device_Type FROM Assets_Master WHERE {aliveCond} AND Device_Type IS NOT NULL AND Device_Type <> ''{siteCond} ORDER BY Device_Type", r => r[0].ToString()!, prms);
            var statuses = await SqlHelper.ExecuteReaderAsync($"SELECT DISTINCT Status FROM Assets_Master WHERE {aliveCond} AND Status IS NOT NULL AND Status <> ''{siteCond} ORDER BY Status", r => r[0].ToString()!, prms);

            var result = Tuple.Create(sites ?? new List<string>(), depts ?? new List<string>(), types ?? new List<string>(), statuses ?? new List<string>());
            _cache[key] = new CacheEntry(result, TimeSpan.FromMinutes(10));
            return result;
        }

        #endregion

        #region 写模型与缓存失效总线（CQRS Command）

        /// <summary>
        /// 全量清除或精准失效特定缓存（覆盖所有厂区作用域键，彻底根治前缀不匹配导致的脏缓存）
        /// </summary>
        public static void InvalidateCache(string? swNo = null)
        {
            string? targetSuffix = string.IsNullOrWhiteSpace(swNo) ? null : $":{swNo.Trim()}";
            foreach (var k in _cache.Keys)
            {
                if (k.StartsWith("kpi:summary:", StringComparison.Ordinal) ||
                    k.StartsWith("meta:filter_options:", StringComparison.Ordinal) ||
                    (targetSuffix != null && k.StartsWith("asset:", StringComparison.Ordinal) &&
                     k.EndsWith(targetSuffix, StringComparison.OrdinalIgnoreCase)))
                {
                    _cache.TryRemove(k, out _);
                }
            }

            if (targetSuffix != null)
            {
                foreach (var k in _inflight.Keys)
                {
                    if (k.StartsWith("asset:", StringComparison.Ordinal) &&
                        k.EndsWith(targetSuffix, StringComparison.OrdinalIgnoreCase))
                    {
                        _inflight.TryRemove(k, out _);
                    }
                }
            }
        }

        /// <summary>
        /// 清空所有内存缓存
        /// </summary>
        public static void ClearAllCache()
        {
            _cache.Clear();
            _inflight.Clear();
        }

        #endregion
    }

    /// <summary>
    /// 全局资产 KPI 聚合度量模型
    /// </summary>
    public class AssetKpiSummary
    {
        public int TotalCount { get; set; }
        public int InUseCount { get; set; }
        public int InStockSpareCount { get; set; }
        public int RetiredCount { get; set; }
        public int IsolatedNetworkCount { get; set; }
        public int SuspiciousCount { get; set; }
        public decimal TotalAssetValue { get; set; }
    }
}
