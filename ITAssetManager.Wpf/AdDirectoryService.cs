using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.DirectoryServices;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using ITAssetManager;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// AD 域（LDAP）反查服务：在资产采集结果上补充登录用户的真实姓名/工号/联系方式、
    /// 以及计算机对象的 OU 路径与厂区/部门映射、域活跃状态。
    /// 设计要点：
    ///   1. 全部为 async/await，UI 线程不被阻塞（DHCP/手动触发时尤其重要；
    ///      采集流程中本服务在后台采集线程调用，同样不阻塞 UI）。
    ///   2. 对同一用户/计算机的 LDAP 查询使用「按 key 去重的在途 Task 缓存」，
    ///      同一用户登录多台机器时只查一次域控，避免高并发 LDAP 请求风暴。
    ///   3. 任何 AD 异常都被吞掉并回退为“本地账户/未加域”，绝不中断采集主流程。
    /// </summary>
    public static class AdDirectoryService
    {
        private sealed record TimedTask<T>(Task<T> Task, long CreatedAtMs);
        private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(30);
        private const int MaxCacheEntries = 2000;

        // —— 带 TTL 与容量上限的在途任务缓存：相同 key 返回同一 Task，并发下只发起一次实际 LDAP 查询 ——
        private static readonly ConcurrentDictionary<string, TimedTask<AdUserEntry?>> UserCache = new();
        private static readonly ConcurrentDictionary<string, TimedTask<AdComputerEntry?>> ComputerCache = new();

        /// <summary>
        /// 对单台采集结果做 AD 增强。失败时仅设置域状态兜底，不抛异常。
        /// </summary>
        public static async Task EnrichAsync(MachineDiscoveryResult result)
        {
            if (result == null) return;
            try
            {
                string raw = result.RawLogonAccount ?? string.Empty;
                if (string.IsNullOrWhiteSpace(raw))
                {
                    result.AdDomainStatus = "本地账户";
                    return;
                }

                (string domain, string user) = AssetDiscoveryService.SplitAccount(raw);
                if (string.IsNullOrWhiteSpace(user))
                {
                    result.AdDomainStatus = "本地账户";
                    return;
                }

                // 本地账户兜底：域前缀等于本机名（如 COMPUTER\Administrator）视为本地账号，跳过 LDAP
                if (!string.IsNullOrWhiteSpace(domain)
                    && string.Equals(domain, result.HostName, StringComparison.OrdinalIgnoreCase))
                {
                    result.AdDomainStatus = "本地账户";
                    return;
                }

                // —— 反查登录用户 ——
                AdUserEntry? userEntry = await GetUserEntryAsync(user);
                if (userEntry != null)
                {
                    result.AdEnriched = true;
                    result.AdDisplayName = userEntry.DisplayName;
                    result.AdSamAccountName = user;
                    result.AdDepartment = userEntry.Department;
                    result.AdEmail = userEntry.Mail;
                    result.AdPhone = userEntry.Phone;
                    if (!string.IsNullOrWhiteSpace(userEntry.DisplayName))
                    {
                        result.OwnerName = userEntry.DisplayName;
                    }
                }

                // —— 反查计算机对象 OU（厂区/部门/最后活跃时间）——
                AdComputerEntry? comp = await GetComputerEntryAsync(result.HostName);
                if (comp != null)
                {
                    result.AdOuPath = comp.OuPath;
                    result.AdSite = comp.Site;
                    if (string.IsNullOrEmpty(result.AdDepartment)) result.AdDepartment = comp.Department;

                    if (comp.LastLogon.HasValue)
                    {
                        result.AdLastLogonText = comp.LastLogon.Value.ToString("yyyy-MM-dd");
                        int days = (int)(DateTime.Now - comp.LastLogon.Value).TotalDays;
                        result.AdDomainStatus = days > 30 ? "30天未登录" : "在线";
                    }
                    else if (!result.AdEnriched)
                    {
                        result.AdDomainStatus = "未加域";
                    }
                }
                else if (!result.AdEnriched)
                {
                    result.AdDomainStatus = "未加域";
                }

                if (string.IsNullOrEmpty(result.AdDomainStatus))
                    result.AdDomainStatus = result.AdEnriched ? "在线" : "未加域";
            }
            catch
            {
                // 绝不因 AD 查询异常中断采集
                if (string.IsNullOrEmpty(result.AdDomainStatus))
                    result.AdDomainStatus = "未加域";
            }
        }

        // ==================== 缓存查询（去重） ====================

        private static Task<AdUserEntry?> GetUserEntryAsync(string sam)
        {
            string key = sam.ToLowerInvariant();
            long now = Environment.TickCount64;
            if (UserCache.TryGetValue(key, out var existing) && (now - existing.CreatedAtMs) < (long)CacheTtl.TotalMilliseconds)
            {
                return existing.Task;
            }
            if (UserCache.Count >= MaxCacheEntries) UserCache.Clear();

            var created = new TimedTask<AdUserEntry?>(Task.Run(() =>
            {
                AdUserEntry? entry = QueryUser(key);
                if (entry == null) UserCache.TryRemove(key, out _);
                return entry;
            }), now);
            UserCache[key] = created;
            return created.Task;
        }

        private static Task<AdComputerEntry?> GetComputerEntryAsync(string host)
        {
            string key = (host ?? string.Empty).ToLowerInvariant();
            long now = Environment.TickCount64;
            if (ComputerCache.TryGetValue(key, out var existing) && (now - existing.CreatedAtMs) < (long)CacheTtl.TotalMilliseconds)
            {
                return existing.Task;
            }
            if (ComputerCache.Count >= MaxCacheEntries) ComputerCache.Clear();

            var created = new TimedTask<AdComputerEntry?>(Task.Run(() =>
            {
                AdComputerEntry? entry = QueryComputer(key);
                if (entry == null) ComputerCache.TryRemove(key, out _);
                return entry;
            }), now);
            ComputerCache[key] = created;
            return created.Task;
        }

        // ==================== 底层 LDAP ====================

        private const AuthenticationTypes SecureLdapAuth = AuthenticationTypes.Secure | AuthenticationTypes.Sealing | AuthenticationTypes.Signing;

        private static string? GetDomainDn()
        {
            try
            {
                using var rootDse = new DirectoryEntry("LDAP://RootDSE", null, null, SecureLdapAuth);
                object? nc = rootDse.Properties["defaultNamingContext"].Value;
                return nc?.ToString();
            }
            catch
            {
                return null;
            }
        }

        private static AdUserEntry? QueryUser(string sam)
        {
            try
            {
                string? domainDn = GetDomainDn();
                if (domainDn == null) return null;

                using var root = new DirectoryEntry("LDAP://" + domainDn, null, null, SecureLdapAuth);
                using var searcher = new DirectorySearcher(root)
                {
                    Filter = "(&(objectClass=user)(sAMAccountName=" + EscapeLdap(sam) + "))",
                    PageSize = 1000,
                    SizeLimit = 2,
                    ServerTimeLimit = TimeSpan.FromSeconds(8),
                    ClientTimeout = TimeSpan.FromSeconds(8)
                };
                searcher.PropertiesToLoad.AddRange(new[]
                {
                    "displayName", "department", "telephoneNumber", "mobile", "mail", "distinguishedName"
                });

                SearchResult? sr = searcher.FindOne();
                if (sr == null) return null;

                return new AdUserEntry
                {
                    DisplayName = Prop(sr, "displayName"),
                    Department = Prop(sr, "department"),
                    Mail = Prop(sr, "mail"),
                    Phone = string.IsNullOrWhiteSpace(Prop(sr, "telephoneNumber"))
                        ? Prop(sr, "mobile")
                        : Prop(sr, "telephoneNumber")
                };
            }
            catch
            {
                return null;
            }
        }

        private static AdComputerEntry? QueryComputer(string host)
        {
            if (string.IsNullOrWhiteSpace(host)) return null;
            try
            {
                string? domainDn = GetDomainDn();
                if (domainDn == null) return null;

                using var root = new DirectoryEntry("LDAP://" + domainDn, null, null, SecureLdapAuth);
                using var searcher = new DirectorySearcher(root)
                {
                    // 计算机 sAMAccountName 以 $ 结尾
                    Filter = "(&(objectClass=computer)(sAMAccountName=" + EscapeLdap(host) + "$))",
                    PageSize = 1000,
                    SizeLimit = 2,
                    ServerTimeLimit = TimeSpan.FromSeconds(8),
                    ClientTimeout = TimeSpan.FromSeconds(8)
                };
                searcher.PropertiesToLoad.AddRange(new[] { "distinguishedName", "lastLogonTimestamp" });

                SearchResult? sr = searcher.FindOne();
                if (sr == null) return null;

                string dn = Prop(sr, "distinguishedName");
                (string site, string dept, string ouPath) = ParseOu(dn);
                return new AdComputerEntry
                {
                    Site = site,
                    Department = dept,
                    OuPath = ouPath,
                    LastLogon = ParseLastLogon(sr.Properties["lastLogonTimestamp"]?.Count > 0 ? sr.Properties["lastLogonTimestamp"][0] : null)
                };
            }
            catch
            {
                return null;
            }
        }

        // ==================== 解析辅助 ====================

        /// <summary>
        /// 解析 distinguishedName 的 OU 链：DN 中 OU 顺序为「叶 -> 根」，
        /// 取末级 OU 为「部门」、父级 OU 为「厂区」（对应常见的 OU=部门,OU=厂区,DC=... 结构）。
        /// </summary>
        private static (string Site, string Department, string OuPath) ParseOu(string dn)
        {
            List<string> ouParts = new List<string>();
            foreach (Match m in Regex.Matches(dn ?? string.Empty, @"OU=([^,]+)", RegexOptions.IgnoreCase))
                ouParts.Add(m.Groups[1].Value.Trim());

            string dept = ouParts.Count > 0 ? ouParts[0] : string.Empty;
            string site = ouParts.Count > 1 ? ouParts[1] : string.Empty;
            return (site, dept, dn ?? string.Empty);
        }

        private static DateTime? ParseLastLogon(object? value)
        {
            if (value == null) return null;
            long ticks;
            try
            {
                // 常见情况：属性直接以 long 形式返回
                ticks = Convert.ToInt64(value);
            }
            catch
            {
                // ADSI 返回的是 IADsLargeInteger COM 对象（System.__ComObject），
                // 需用 HighPart / LowPart 拼成 64 位 FILETIME，否则 Convert.ToInt64 会抛 InvalidCastException
                try
                {
                    dynamic li = value;
                    int high = (int)li.HighPart;
                    int low = (int)li.LowPart;
                    ticks = (long)high << 32 | (uint)low;
                }
                catch
                {
                    return null;
                }
            }
            if (ticks <= 0) return null;
            try { return DateTime.FromFileTime(ticks); }
            catch { return null; }
        }

        private static string Prop(SearchResult sr, string name)
        {
            var col = sr.Properties[name];
            return col != null && col.Count > 0 ? (col[0]?.ToString() ?? string.Empty) : string.Empty;
        }

        /// <summary>LDAP 过滤值完整 RFC 4515 转义（含 NUL 字节，防注入与特殊字符导致查询失败）</summary>
        internal static string EscapeLdap(string value)
        {
            if (string.IsNullOrEmpty(value)) return value ?? string.Empty;
            return value
                .Replace("\\", "\\5c")
                .Replace("*", "\\2a")
                .Replace("(", "\\28")
                .Replace(")", "\\29")
                .Replace("\0", "\\00")
                .Replace("&", "\\26")
                .Replace("/", "\\2f");
        }

        // ==================== 内部实体 ====================

        private sealed class AdUserEntry
        {
            public string DisplayName { get; set; } = string.Empty;
            public string Department { get; set; } = string.Empty;
            public string Mail { get; set; } = string.Empty;
            public string Phone { get; set; } = string.Empty;
        }

        private sealed class AdComputerEntry
        {
            public string Site { get; set; } = string.Empty;
            public string Department { get; set; } = string.Empty;
            public string OuPath { get; set; } = string.Empty;
            public DateTime? LastLogon { get; set; }
        }
    }
}
