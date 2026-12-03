using System;
using System.DirectoryServices;
using System.Runtime.Versioning;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace ITAssetManager
{
    /// <summary>
    /// 企业级 Windows LAPS（本地管理员密码解决方案）动态凭据解析服务
    /// 解决痛点：现代企业中每台电脑的本地 Administrator 密码由 AD 动态生成且互不相同；
    /// 远程扫描时无需硬编码静态管理员密码，扫描前从 Active Directory 动态提取目标主机的 LAPS 密码。
    /// </summary>
    [SupportedOSPlatform("windows")]
    public static class LapsCredentialService
    {
        /// <summary>
        /// 检查当前运行环境是否加入 Active Directory 域
        /// </summary>
        public static bool IsDomainJoined()
        {
            try
            {
                using DirectoryEntry rootDse = new DirectoryEntry("LDAP://RootDSE");
                object? defaultNamingContext = rootDse.Properties["defaultNamingContext"]?.Value;
                return defaultNamingContext != null && !string.IsNullOrWhiteSpace(defaultNamingContext.ToString());
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 从 Active Directory 中动态查询指定计算机的 LAPS 管理员密码。
        /// 优先查询 Windows 11 / Server 2022 的现代 LAPS (msLAPS-Password)，
        /// 次选经典 LAPS (ms-Mcs-AdmPwd)。
        /// </summary>
        /// <param name="computerName">主机名或 IP（若为 IP 则需确保能解析出机器名）</param>
        /// <param name="domain">指定域（可选，为空默认使用当前计算机所在的域）</param>
        /// <returns>(成功与否, 密码明文, 错误或状态诊断信息)</returns>
        public static async Task<(bool Success, string Password, string ErrorMessage)> QueryLapsPasswordAsync(string computerName, string domain = "")
        {
            return await Task.Run(() =>
            {
                if (string.IsNullOrWhiteSpace(computerName))
                {
                    return (false, string.Empty, "主机名为空");
                }

                // 清洗主机名：若传入的是 IP，则先执行 PTR 反向 DNS 解析为计算机名，再去除 FQDN 后缀，防把 192.168.1.50 截成 "192"
                string cleanHost = computerName.Trim();
                if (cleanHost.StartsWith(@"\\")) cleanHost = cleanHost.Substring(2);
                if (System.Net.IPAddress.TryParse(cleanHost, out System.Net.IPAddress? parsedIp))
                {
                    string? ptr = LanScanner.ResolveHostNameAsync(parsedIp, TimeSpan.FromMilliseconds(1500)).GetAwaiter().GetResult();
                    if (string.IsNullOrWhiteSpace(ptr))
                    {
                        return (false, string.Empty, $"目标 {cleanHost} 为 IP 地址且反向 DNS 无主机名记录，无法按计算机名在 AD 中查询 LAPS 密码。");
                    }
                    cleanHost = ptr.Trim();
                }
                int dotIdx = cleanHost.IndexOf('.');
                if (dotIdx > 0) cleanHost = cleanHost.Substring(0, dotIdx);

                if (!IsValidHostToken(cleanHost))
                {
                    return (false, string.Empty, "主机名包含非法字符，已拒绝 LDAP 查询。");
                }

                string cleanDomain = (domain ?? string.Empty).Trim();
                if (!string.IsNullOrEmpty(cleanDomain) && !IsValidDomainToken(cleanDomain))
                {
                    return (false, string.Empty, "域名参数包含非法字符，已拒绝 LDAP 查询。");
                }

                try
                {
                    const AuthenticationTypes secureAuth = AuthenticationTypes.Secure | AuthenticationTypes.Sealing | AuthenticationTypes.Signing;
                    string ldapPath = string.IsNullOrEmpty(cleanDomain) ? "LDAP://RootDSE" : $"LDAP://{cleanDomain}/RootDSE";
                    string defaultNamingContext;
                    using (DirectoryEntry rootDse = new DirectoryEntry(ldapPath, null, null, secureAuth))
                    {
                        object? dnc = rootDse.Properties["defaultNamingContext"]?.Value;
                        if (dnc == null)
                        {
                            return (false, string.Empty, "未能连接至 Active Directory 域控制器，可能当前设备未加域或网络离线");
                        }
                        defaultNamingContext = dnc.ToString()!;
                    }

                    string searchRootPath = string.IsNullOrEmpty(cleanDomain)
                        ? $"LDAP://{defaultNamingContext}"
                        : $"LDAP://{cleanDomain}/{defaultNamingContext}";

                    string escapedHost = EscapeLdapFilterValue(cleanHost);
                    using DirectoryEntry searchRoot = new DirectoryEntry(searchRootPath, null, null, secureAuth);
                    using DirectorySearcher searcher = new DirectorySearcher(searchRoot)
                    {
                        Filter = $"(&(objectCategory=computer)(sAMAccountName={escapedHost}$))",
                        SearchScope = SearchScope.Subtree,
                        ServerTimeLimit = TimeSpan.FromSeconds(10),
                        ClientTimeout = TimeSpan.FromSeconds(10)
                    };

                    // 加载经典 LAPS 与现代 Windows LAPS 属性
                    searcher.PropertiesToLoad.Add("ms-Mcs-AdmPwd");             // 经典 LAPS 密码明文
                    searcher.PropertiesToLoad.Add("msLAPS-Password");           // 现代 LAPS 密码
                    searcher.PropertiesToLoad.Add("msLAPS-PasswordExpirationTime");
                    searcher.PropertiesToLoad.Add("dNSHostName");

                    SearchResult? result = searcher.FindOne();
                    if (result == null)
                    {
                        return (false, string.Empty, $"域控中未找到计算机对象 [{cleanHost}$]，请确认该机器已加入域。");
                    }

                    // 1. 尝试现代 Windows LAPS 属性
                    if (result.Properties.Contains("msLAPS-Password") && result.Properties["msLAPS-Password"].Count > 0)
                    {
                        object? lapsVal = result.Properties["msLAPS-Password"][0];
                        if (lapsVal is string jsonStr && !string.IsNullOrWhiteSpace(jsonStr))
                        {
                            // 现代 Windows LAPS 可能以 JSON 结构存储：{"n":"Administrator","p":"..."}
                            try
                            {
                                using JsonDocument doc = JsonDocument.Parse(jsonStr);
                                if (doc.RootElement.TryGetProperty("p", out JsonElement pEl))
                                {
                                    string p = pEl.GetString() ?? string.Empty;
                                    if (!string.IsNullOrEmpty(p)) return (true, p, "已通过 Windows LAPS (现代) 成功提取");
                                }
                            }
                            catch
                            {
                                // 若非 JSON 则视为直接明文
                                return (true, jsonStr, "已通过 Windows LAPS 成功提取");
                            }
                        }
                        else if (lapsVal is byte[] bytes)
                        {
                            string p = Encoding.UTF8.GetString(bytes);
                            return (true, p, "已通过 Windows LAPS 成功提取");
                        }
                    }

                    // 2. 尝试经典 LAPS 属性 (ms-Mcs-AdmPwd)
                    if (result.Properties.Contains("ms-Mcs-AdmPwd") && result.Properties["ms-Mcs-AdmPwd"].Count > 0)
                    {
                        string pwd = result.Properties["ms-Mcs-AdmPwd"][0]?.ToString() ?? string.Empty;
                        if (!string.IsNullOrWhiteSpace(pwd))
                        {
                            return (true, pwd, "已通过 Active Directory 经典 LAPS (ms-Mcs-AdmPwd) 成功提取");
                        }
                    }

                    return (false, string.Empty, $"已找到域计算机 [{cleanHost}]，但未读取到 LAPS 密码。原因：当前登录账号无权读取该 OU 的 ms-Mcs-AdmPwd 属性，或该机未启用 LAPS 策略。");
                }
                catch (Exception ex)
                {
                    return (false, string.Empty, $"查询 LAPS 密码发生异常：{ex.Message}");
                }
            });
        }

        /// <summary>RFC 4515 完整 LDAP 过滤器值转义（含 NUL 字节，彻底杜绝 LDAP 注入）</summary>
        public static string EscapeLdapFilterValue(string input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;
            var sb = new StringBuilder(input.Length + 8);
            foreach (char c in input)
            {
                switch (c)
                {
                    case '\\': sb.Append(@"\5c"); break;
                    case '*': sb.Append(@"\2a"); break;
                    case '(': sb.Append(@"\28"); break;
                    case ')': sb.Append(@"\29"); break;
                    case '\0': sb.Append(@"\00"); break;
                    default: sb.Append(c); break;
                }
            }
            return sb.ToString();
        }

        public static bool IsValidHostToken(string host)
        {
            if (string.IsNullOrEmpty(host) || host.Length > 63) return false;
            foreach (char c in host)
            {
                if (!((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-' || c == '_'))
                    return false;
            }
            return true;
        }

        public static bool IsValidDomainToken(string domain)
        {
            if (string.IsNullOrEmpty(domain) || domain.Length > 253) return false;
            foreach (char c in domain)
            {
                if (!((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '-' || c == '.'))
                    return false;
            }
            return true;
        }
    }
}
