using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 企业级 DHCP 租约读取与解析服务：
    /// 1. 支持 Windows Server DHCP 在线读取（PowerShell / Netsh 双通道）；
    /// 2. 支持从 Windows DHCP 管理控制台导出的全部制表符文本、保留地址文本（GBK/UTF-8）；
    /// 3. 支持主流路由器（华为/华三/爱快/OpenWrt/深信服）租约表与 CSV 文件；
    /// 4. 支持批量扫描文件夹与多文件合并解析。
    /// </summary>
    public static class DhcpService
    {
        /// <summary>
        /// 读取在线活跃租约（含 Active 与 ReservationActive）。
        /// </summary>
        public static async Task<(List<DhcpLeaseItem> Leases, string? Error)> GetLeasesAsync(string server, string? scope = null)
        {
            if (string.IsNullOrWhiteSpace(server))
                return (new List<DhcpLeaseItem>(), "请填写 DHCP 服务器地址。");

            string srv = server.Trim();
            string? sc = string.IsNullOrWhiteSpace(scope) ? null : scope.Trim();

            // 1. 尝试 PowerShell RSAT 模块
            string script = BuildScript(srv, sc);
            string? tempFile = null;
            try
            {
                tempFile = Path.Combine(Path.GetTempPath(), "itam_dhcp_" + Guid.NewGuid().ToString("N") + ".ps1");
                await File.WriteAllTextAsync(tempFile, script, Encoding.UTF8);

                string output = await RunPowerShellFileAsync(tempFile);
                List<DhcpLeaseItem> leases = ParseJsonLeases(output);
                if (leases.Count > 0)
                {
                    leases = leases
                        .GroupBy(l => l.IpAddress, StringComparer.OrdinalIgnoreCase)
                        .Select(g => g.First())
                        .ToList();
                    return (leases, null);
                }
            }
            catch (Exception ex)
            {
                // 如果是 RSAT 未安装或连接被拒，尝试 netsh 命令行降级
                try
                {
                    var netshResult = await TryNetshGetLeasesAsync(srv, sc);
                    if (netshResult.Count > 0)
                    {
                        return (netshResult, null);
                    }
                }
                catch { }

                string msg = ex.Message;
                if (msg.Contains("0x800706BA") || msg.Contains("RPC") || msg.Contains("1753") || msg.Contains("无法获取 DHCP 服务器"))
                {
                    msg = $"无法直连 DHCP 服务器 ({server})。\n\n💡 推荐解决办法：\n" +
                          "1. 【最便捷】在 Windows DHCP 管理器中，右键作用域下的「地址租用」→「导出列表」保存为 txt，然后点击下方的「📁 导入租约文件夹」一键载入；\n" +
                          "2. 若要直连：需在目标服务器防火墙放行 135/RPC 端口，且当前登录账号需在 DHCP Administrators 组中。";
                }
                else if (msg.Contains("RSAT") || msg.Contains("Get-DhcpServerv4Scope"))
                {
                    msg = "当前电脑未安装 RSAT DHCP 管理工具。\n\n💡 推荐做法：在 DHCP 控制台中导出租约文件，点击「📁 导入租约文件夹」或「加载文件」直接秒级导入全部网段！";
                }
                return (new List<DhcpLeaseItem>(), "DHCP 直连失败：" + msg);
            }
            finally
            {
                if (tempFile != null)
                {
                    try { File.Delete(tempFile); } catch { }
                }
            }

            return (new List<DhcpLeaseItem>(), "未从服务器查询到活跃租约。");
        }

        private static bool IsValidHostOrIp(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return false;
            string v = value.Trim();
            if (System.Net.IPAddress.TryParse(v, out _)) return true;
            return v.Length <= 253 && Regex.IsMatch(v, @"^[A-Za-z0-9][A-Za-z0-9.-]*[A-Za-z0-9]$");
        }

        private static bool IsValidScopeIp(string? scope)
        {
            if (string.IsNullOrWhiteSpace(scope)) return true;
            return System.Net.IPAddress.TryParse(scope.Trim(), out _);
        }

        private static async Task<List<DhcpLeaseItem>> TryNetshGetLeasesAsync(string server, string? scope)
        {
            if (!IsValidHostOrIp(server) || !IsValidScopeIp(scope))
                throw new ArgumentException("DHCP 服务器地址或作用域格式非法。");

            string netshPath = Path.Combine(Environment.SystemDirectory, "netsh.exe");
            ProcessStartInfo psi = new ProcessStartInfo
            {
                FileName = File.Exists(netshPath) ? netshPath : "netsh.exe",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            psi.ArgumentList.Add("dhcp");
            psi.ArgumentList.Add("server");
            psi.ArgumentList.Add($@"\\{server.Trim()}");
            if (string.IsNullOrWhiteSpace(scope))
            {
                psi.ArgumentList.Add("show");
                psi.ArgumentList.Add("scope");
            }
            else
            {
                psi.ArgumentList.Add("scope");
                psi.ArgumentList.Add(scope.Trim());
                psi.ArgumentList.Add("show");
                psi.ArgumentList.Add("clients");
                psi.ArgumentList.Add("1");
            }

            using Process process = new Process { StartInfo = psi };
            if (!process.Start()) return new List<DhcpLeaseItem>();
            using var cts = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(20));
            Task<string> stdOutTask = process.StandardOutput.ReadToEndAsync(cts.Token);
            Task<string> stdErrTask = process.StandardError.ReadToEndAsync(cts.Token);
            try
            {
                await process.WaitForExitAsync(cts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                try { process.Kill(entireProcessTree: true); } catch { }
                return new List<DhcpLeaseItem>();
            }
            string outText = await stdOutTask.ConfigureAwait(false);
            _ = await stdErrTask.ConfigureAwait(false);

            return ParseTextLeases(outText, "Netsh");
        }

        private static string BuildScript(string server, string? scope)
        {
            if (!IsValidHostOrIp(server) || !IsValidScopeIp(scope))
                throw new ArgumentException("DHCP 服务器地址或作用域格式非法。");

            string srv = EscapePs(server.Trim());
            string scopeFilter = !string.IsNullOrWhiteSpace(scope) ? "'" + EscapePs(scope.Trim()) + "'" : "$null";

            return $@"
$ProgressPreference = 'SilentlyContinue'
$srv = '{srv}'
$scopeParam = {scopeFilter}

if (-not (Get-Command Get-DhcpServerv4Scope -ErrorAction SilentlyContinue)) {{
    throw 'RSAT_NOT_INSTALLED: 当前系统未安装 RSAT DHCP 模块（DhcpServer）。'
}}

$selectProps = @(
    @{{N='IPAddress';E={{"""" + $_.IPAddress}}}},
    @{{N='ScopeId';E={{"""" + $_.ScopeId}}}},
    'ClientId',
    'HostName',
    'AddressState',
    @{{N='LeaseExpiryTime';E={{"""" + $_.LeaseExpiryTime}}}}
)

$leases = @()
if ($scopeParam) {{
    $leases = @(Get-DhcpServerv4Lease -ComputerName $srv -ScopeId $scopeParam | Where-Object {{ $_.AddressState -like '*Active*' }})
}} else {{
    $scopes = @(Get-DhcpServerv4Scope -ComputerName $srv)
    foreach ($sc in $scopes) {{
        $sub = @(Get-DhcpServerv4Lease -ComputerName $srv -ScopeId $sc.ScopeId -ErrorAction SilentlyContinue | Where-Object {{ $_.AddressState -like '*Active*' }})
        if ($sub) {{ $leases += $sub }}
    }}
}}

if ($leases.Count -gt 0) {{
    $leases | Select-Object $selectProps | ConvertTo-Json -Compress
}} else {{
    '[]'
}}
";
        }

        private static readonly Regex Hex12 = new Regex("^[0-9A-Fa-f]{12}$", RegexOptions.Compiled);
        private static readonly Regex HexPair = new Regex("^[0-9A-Fa-f]{2}$", RegexOptions.Compiled);

        /// <summary>规范化 MAC 地址为 AA-BB-CC-DD-EE-FF 格式</summary>
        public static string NormalizeMac(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            string s = raw.Trim();
            
            // 已经是 AA-BB-CC-DD-EE-FF 或 AA:BB:CC:DD:EE:FF
            if (s.Contains('-') || s.Contains(':'))
            {
                string[] parts = s.Split(new[] { '-', ':' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 6 && parts.All(p => HexPair.IsMatch(p)))
                    return string.Join("-", parts.Select(p => p.ToUpperInvariant()));
            }

            // 12 位纯十六进制 (如 Windows DHCP 导出的 c0f87f94ffd4)
            string stripped = new string(s.Where(char.IsLetterOrDigit).ToArray());
            if (Hex12.IsMatch(stripped))
            {
                return string.Join("-", Enumerable.Range(0, 6).Select(i => stripped.Substring(i * 2, 2).ToUpperInvariant()));
            }

            return s.ToUpperInvariant();
        }

        private static List<DhcpLeaseItem> ParseJsonLeases(string rawOutput)
        {
            var list = new List<DhcpLeaseItem>();
            if (string.IsNullOrWhiteSpace(rawOutput)) return list;

            string json = rawOutput.Trim();
            int idxArr = json.IndexOf('[');
            int idxObj = json.IndexOf('{');
            int start = -1;
            if (idxArr >= 0 && idxObj >= 0) start = Math.Min(idxArr, idxObj);
            else if (idxArr >= 0) start = idxArr;
            else if (idxObj >= 0) start = idxObj;

            if (start > 0) json = json.Substring(start);
            int end = json.LastIndexOf(idxArr >= 0 && (idxObj < 0 || idxArr < idxObj) ? ']' : '}');
            if (end >= 0 && end < json.Length - 1) json = json.Substring(0, end + 1);

            try
            {
                using JsonDocument doc = JsonDocument.Parse(json);
                var elements = new List<JsonElement>();
                if (doc.RootElement.ValueKind == JsonValueKind.Array)
                    foreach (JsonElement e in doc.RootElement.EnumerateArray()) elements.Add(e);
                else if (doc.RootElement.ValueKind == JsonValueKind.Object)
                    elements.Add(doc.RootElement);

                foreach (JsonElement el in elements)
                {
                    string ip = GetStr(el, "IPAddress");
                    if (string.IsNullOrWhiteSpace(ip)) continue;

                    list.Add(new DhcpLeaseItem
                    {
                        ScopeName = GetStr(el, "ScopeId"),
                        IpAddress = ip,
                        MacAddress = NormalizeMac(GetStr(el, "ClientId")),
                        HostName = GetStr(el, "HostName"),
                        AddressState = GetStr(el, "AddressState"),
                        LeaseExpiryTime = GetStr(el, "LeaseExpiryTime")
                    });
                }
            }
            catch { }

            return list;
        }

        private static string GetStr(JsonElement obj, string prop)
        {
            if (!obj.TryGetProperty(prop, out JsonElement v)) return string.Empty;
            if (v.ValueKind == JsonValueKind.String) return v.GetString() ?? string.Empty;
            if (v.ValueKind == JsonValueKind.Null) return string.Empty;
            return v.GetRawText().Trim('"');
        }

        /// <summary>
        /// 从任意文本、MMC 导出制表符表、保留记录或路由器日志中提取租约
        /// </summary>
        public static List<DhcpLeaseItem> ParseTextLeases(string text, string defaultScope = "")
        {
            var result = new List<DhcpLeaseItem>();
            if (string.IsNullOrWhiteSpace(text)) return result;

            string[] lines = text.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            var ipRegex = new Regex(@"\b(?:(?:25[0-5]|2[0-4][0-9]|[01]?[0-9][0-9]?)\.){3}(?:25[0-5]|2[0-4][0-9]|[01]?[0-9][0-9]?)\b");

            foreach (string line in lines)
            {
                string l = line.Trim();
                if (string.IsNullOrWhiteSpace(l) || l.StartsWith("#") || l.StartsWith("//") || l.StartsWith("客户端 IP")) continue;

                // 1. Windows DHCP MMC 制表符 (Tab) 导出格式匹配
                if (l.Contains('\t'))
                {
                    string[] cols = l.Split('\t');
                    if (cols.Length >= 2 && ipRegex.IsMatch(cols[0].Trim()))
                    {
                        string ip = cols[0].Trim();
                        string devName = cols.Length >= 2 ? cols[1].Trim() : "";
                        string leaseExp = cols.Length >= 3 ? cols[2].Trim() : "";
                        string rawMac = cols.Length >= 5 ? cols[4].Trim() : "";
                        string mac = NormalizeMac(rawMac);
                        string state = (leaseExp.Contains("保留") || l.Contains("Reservation")) ? "ReservationActive" : "Active";

                        result.Add(new DhcpLeaseItem
                        {
                            ScopeName = defaultScope,
                            IpAddress = ip,
                            MacAddress = mac,
                            HostName = devName,
                            AddressState = state,
                            LeaseExpiryTime = !string.IsNullOrEmpty(leaseExp) ? leaseExp : DateTime.Now.AddDays(1).ToString("yyyy-MM-dd HH:mm")
                        });
                        continue;
                    }
                }

                // 2. Windows DHCP 保留节点导出格式：[10.190.50.2] CNBYG, IPPBX, Yeastar_P570
                var matchBracket = Regex.Match(l, @"^\[(\d+\.\d+\.\d+\.\d+)\]\s*(.*)$");
                if (matchBracket.Success)
                {
                    string ip = matchBracket.Groups[1].Value;
                    string host = matchBracket.Groups[2].Value.Trim();
                    result.Add(new DhcpLeaseItem
                    {
                        ScopeName = defaultScope,
                        IpAddress = ip,
                        MacAddress = string.Empty,
                        HostName = host,
                        AddressState = "ReservationActive",
                        LeaseExpiryTime = "永久保留"
                    });
                    continue;
                }

                // 3. 通用正则行匹配（提取 IP 与 MAC）
                var ipMatch = ipRegex.Match(l);
                if (ipMatch.Success)
                {
                    string ip = ipMatch.Value;
                    string mac = string.Empty;

                    // 匹配 MAC
                    var macMatch = Regex.Match(l, @"([0-9A-Fa-f]{2}[:-]){5}([0-9A-Fa-f]{2})|([0-9A-Fa-f]{4}\.[0-9A-Fa-f]{4}\.[0-9A-Fa-f]{4})|\b[0-9A-Fa-f]{12}\b");
                    if (macMatch.Success)
                    {
                        mac = NormalizeMac(macMatch.Value);
                    }

                    // 提取主机名（剥离 IP 与 MAC 后的剩余文本）
                    string remaining = l.Replace(ip, "");
                    if (!string.IsNullOrEmpty(macMatch.Value)) remaining = remaining.Replace(macMatch.Value, "");
                    remaining = remaining.Trim(new[] { ',', ';', '\t', ' ', '"', '|', '-', '[', ']' });

                    result.Add(new DhcpLeaseItem
                    {
                        ScopeName = defaultScope,
                        IpAddress = ip,
                        MacAddress = mac,
                        HostName = remaining,
                        AddressState = (l.Contains("保留") || l.Contains("Reservation") || l.Contains("static")) ? "ReservationActive" : "Active",
                        LeaseExpiryTime = DateTime.Now.AddDays(1).ToString("yyyy-MM-dd HH:mm")
                    });
                }
            }

            return result
                .GroupBy(x => x.IpAddress, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .ToList();
        }

        /// <summary>
        /// 自动探测并读取文件内容（自动识别 GBK / UTF-8 / Unicode）
        /// </summary>
        public static string ReadFileWithAutoEncoding(string filePath)
        {
            if (!File.Exists(filePath)) return string.Empty;
            byte[] bytes = File.ReadAllBytes(filePath);
            if (bytes.Length == 0) return string.Empty;

            // UTF-8 BOM
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
                return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);

            // UTF-16 LE
            if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
                return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);

            // 尝试以 GBK / GB2312 解码
            try
            {
                Encoding gbk = Encoding.GetEncoding(936);
                return gbk.GetString(bytes);
            }
            catch
            {
                return Encoding.Default.GetString(bytes);
            }
        }

        /// <summary>
        /// 批量从指定目录下的所有 txt/csv 文件加载并合并租约
        /// </summary>
        public static List<DhcpLeaseItem> LoadFromDirectory(string directoryPath)
        {
            var list = new List<DhcpLeaseItem>();
            if (!Directory.Exists(directoryPath)) return list;

            var files = Directory.GetFiles(directoryPath, "*.*", SearchOption.TopDirectoryOnly)
                .Where(f => f.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)
                         || f.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)
                         || f.EndsWith(".log", StringComparison.OrdinalIgnoreCase));

            foreach (var file in files)
            {
                string fileName = Path.GetFileName(file);
                if (string.Equals(fileName, "dhcp.txt", StringComparison.OrdinalIgnoreCase)) continue;

                string scope = Path.GetFileNameWithoutExtension(file);
                string content = ReadFileWithAutoEncoding(file);
                var items = ParseTextLeases(content, scope);
                list.AddRange(items);
            }

            return list
                .GroupBy(x => x.IpAddress, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .ToList();
        }

        private static string EscapePs(string value)
            => (value ?? string.Empty)
                .Replace("'", "''")
                .Replace("\u2018", "''")
                .Replace("\u2019", "''")
                .Replace("\u201A", "''")
                .Replace("\u201B", "''");

        private static async Task<string> RunPowerShellFileAsync(string filePath)
        {
            string psPath = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
            ProcessStartInfo psi = new ProcessStartInfo
            {
                FileName = File.Exists(psPath) ? psPath : "powershell.exe",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            psi.ArgumentList.Add("-NoProfile");
            psi.ArgumentList.Add("-NonInteractive");
            psi.ArgumentList.Add("-ExecutionPolicy");
            psi.ArgumentList.Add("Bypass");
            psi.ArgumentList.Add("-File");
            psi.ArgumentList.Add(filePath);

            using Process process = new Process { StartInfo = psi, EnableRaisingEvents = true };
            if (!process.Start())
                throw new InvalidOperationException("无法启动 powershell.exe。");

            using var cts = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(30));
            Task<string> stdOut = process.StandardOutput.ReadToEndAsync(cts.Token);
            Task<string> stdErr = process.StandardError.ReadToEndAsync(cts.Token);
            try
            {
                await process.WaitForExitAsync(cts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                try { process.Kill(entireProcessTree: true); } catch { }
                throw new TimeoutException("DHCP PowerShell 查询超时（30秒）。");
            }

            string err = (await stdErr.ConfigureAwait(false))?.Trim() ?? string.Empty;
            string outText = (await stdOut.ConfigureAwait(false))?.Trim() ?? string.Empty;

            if (process.ExitCode != 0)
            {
                string detail = !string.IsNullOrWhiteSpace(err) ? err
                    : (!string.IsNullOrWhiteSpace(outText) ? outText : $"退出码 {process.ExitCode}");
                throw new InvalidOperationException(detail);
            }
            return outText;
        }
    }

    /// <summary>
    /// 单条 DHCP 租约模型
    /// </summary>
    public class DhcpLeaseItem : INotifyPropertyChanged
    {
        private bool _isChecked = true;
        public string ScopeName { get; set; } = string.Empty;
        public string IpAddress { get; set; } = string.Empty;
        public string MacAddress { get; set; } = string.Empty;
        public string HostName { get; set; } = string.Empty;
        public string AddressState { get; set; } = string.Empty;
        public string LeaseExpiryTime { get; set; } = string.Empty;

        public bool IsChecked
        {
            get => _isChecked;
            set { if (_isChecked != value) { _isChecked = value; OnPropertyChanged(nameof(IsChecked)); } }
        }

        public bool IsReserved => AddressState.IndexOf("Reservation", StringComparison.OrdinalIgnoreCase) >= 0
                                  || AddressState.Contains("保留");

        public string LeaseTypeDisplay => IsReserved ? "保留 (固定)" : "动态租约";

        public event PropertyChangedEventHandler? PropertyChanged;
        private void OnPropertyChanged(string name)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}