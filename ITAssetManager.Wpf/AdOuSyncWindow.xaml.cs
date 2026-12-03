using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.DirectoryServices;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf
{
    /// <summary>AD OU 树节点（含子 OU 与计算机，勾选级联）</summary>
    public class AdOuNode : INotifyPropertyChanged
    {
        public string Name { get; set; } = string.Empty;
        public string DistinguishedName { get; set; } = string.Empty;
        public List<object> Children { get; set; } = new List<object>();

        /// <summary>该 OU 及其子树下的计算机总数（展示用，加载时计算）</summary>
        public int ComputerCount { get; set; }

        private bool _isChecked;
        public bool IsChecked
        {
            get => _isChecked;
            set
            {
                if (_isChecked == value) return;
                _isChecked = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsChecked)));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }

    /// <summary>AD 计算机叶子节点</summary>
    public class AdComputerNode : INotifyPropertyChanged
    {
        public string Name { get; set; } = string.Empty;
        public string DnsHostName { get; set; } = string.Empty;

        /// <summary>树中展示名：DNS 名优先（便于直接采集），无 DNS 时用计算机名</summary>
        public string DisplayName => string.IsNullOrWhiteSpace(DnsHostName) ? Name : DnsHostName;

        private bool _isChecked;
        public bool IsChecked
        {
            get => _isChecked;
            set
            {
                if (_isChecked == value) return;
                _isChecked = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsChecked)));
            }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
    }

    /// <summary>
    /// 从 AD 域同步：按厂区 OU（如 CNBYG、CNHKG）树形勾选计算机，免去手动输入 IP 段的繁琐。
    /// 通过 LDAP 读取当前域 OU 层级与各 OU 下计算机（objectCategory=computer），
    /// 勾选 OU 级联勾选其子树全部计算机；「填入主机列表」返回选中主机（DNS 名优先）。
    /// </summary>
    public partial class AdOuSyncWindow : Window
    {
        private List<AdOuNode> _rootNodes = new List<AdOuNode>();
        private readonly AssetRepository _assetRepository = new();
        private AdReconciliationReport? _lastReport;

        /// <summary>勾选中的主机列表（DNS 名优先，其次计算机名）；DialogResult=true 时有效</summary>
        public List<string> SelectedHosts { get; private set; } = new List<string>();

        public AdOuSyncWindow()
        {
            InitializeComponent();
            Loaded += async (_, _) => await LoadAdAsync();
        }

        private async Task LoadAdAsync()
        {
            tvAd.ItemsSource = null;
            _rootNodes = new List<AdOuNode>();
            lblDomain.Text = "正在连接域控制器…";
            btnRefresh.IsEnabled = false;
            btnOk.IsEnabled = false;
            btnSelectAll.IsEnabled = false;
            btnClearAll.IsEnabled = false;
            lblSelected.Text = "已选 0 台";

            try
            {
                string? error = null;
                string? domainName = null;
                List<AdOuNode> nodes = await Task.Run(() => LoadAdTree(out error, out domainName));
                if (nodes.Count == 0)
                {
                    lblDomain.Text = error ?? "未找到 OU 结构。";
                    MessageBox.Show(error ?? "未找到 OU 结构，请确认本机已加入域且能访问域控制器。",
                        "AD 同步", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                _rootNodes = nodes;
                tvAd.ItemsSource = _rootNodes;
                lblDomain.Text = "域：" + (domainName ?? "") + " ｜ OU 树已加载，可展开勾选";
                btnOk.IsEnabled = true;
                btnSelectAll.IsEnabled = true;
                btnClearAll.IsEnabled = true;
            }
            catch (Exception ex)
            {
                lblDomain.Text = "AD 连接失败：" + ex.Message;
                MessageBox.Show("AD 连接失败：" + ex.Message + "\n\n请确认本机已加入域、网络可达域控制器，且当前账号有域读取权限。",
                    "AD 同步", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnRefresh.IsEnabled = true;
            }
        }

        /// <summary>LDAP 读取当前域 OU 树与计算机（后台线程调用；out error 返回失败原因）</summary>
        private static List<AdOuNode> LoadAdTree(out string? error, out string? domainName)
        {
            error = null;
            domainName = null;
            try
            {
                // 1) 读域根（defaultNamingContext），兼容任何域名
                string rootDn;
                using (DirectoryEntry rootDse = new DirectoryEntry("LDAP://RootDSE"))
                {
                    object? nc = rootDse.Properties["defaultNamingContext"].Value;
                    if (nc == null)
                    {
                        error = "无法读取域根（defaultNamingContext）——本机可能未加入域或 DC 不可达。";
                        return new List<AdOuNode>();
                    }
                    rootDn = nc.ToString() ?? string.Empty;
                }
                domainName = rootDn;

                // 2) 从域根递归展开 OU 与计算机
                using (DirectoryEntry root = new DirectoryEntry("LDAP://" + rootDn))
                {
                    AdOuNode rootNode = new AdOuNode
                    {
                        Name = rootDn,
                        DistinguishedName = rootDn
                    };
                    LoadOuChildren(root, rootNode);
                    rootNode.ComputerCount = CountComputers(rootNode);
                    return new List<AdOuNode> { rootNode };
                }
            }
            catch (Exception ex)
            {
                error = "AD 连接失败：" + ex.Message;
                return new List<AdOuNode>();
            }
        }

        private static void LoadOuChildren(DirectoryEntry container, AdOuNode node)
        {
            // 子 OU（一层）——递归展开
            using (DirectorySearcher ouSearch = new DirectorySearcher(container)
            {
                Filter = "(objectClass=organizationalUnit)",
                SearchScope = SearchScope.OneLevel,
                PageSize = 1000,
                SizeLimit = 0
            })
            {
                ouSearch.PropertiesToLoad.Add("name");
                ouSearch.PropertiesToLoad.Add("distinguishedName");
                using (SearchResultCollection results = ouSearch.FindAll())
                {
                    foreach (SearchResult sr in results)
                    {
                        using (DirectoryEntry ouEntry = sr.GetDirectoryEntry())
                        {
                            AdOuNode child = new AdOuNode
                            {
                                Name = sr.Properties["name"]?.Count > 0 ? sr.Properties["name"][0]?.ToString() ?? string.Empty : ouEntry.Name,
                                DistinguishedName = sr.Properties["distinguishedName"]?.Count > 0
                                    ? sr.Properties["distinguishedName"][0]?.ToString() ?? string.Empty
                                    : ouEntry.Properties["distinguishedName"]?.Value?.ToString() ?? string.Empty
                            };
                            LoadOuChildren(ouEntry, child);
                            child.ComputerCount = CountComputers(child);
                            node.Children.Add(child);
                        }
                    }
                }
            }

            // 该 OU 直属计算机（objectCategory=computer）
            using (DirectorySearcher compSearch = new DirectorySearcher(container)
            {
                Filter = "(&(objectCategory=computer))",
                SearchScope = SearchScope.OneLevel,
                PageSize = 1000,
                SizeLimit = 0
            })
            {
                compSearch.PropertiesToLoad.Add("cn");
                compSearch.PropertiesToLoad.Add("dNSHostName");
                using (SearchResultCollection results = compSearch.FindAll())
                {
                    foreach (SearchResult sr in results)
                    {
                        string cn = sr.Properties["cn"]?.Count > 0 ? sr.Properties["cn"][0]?.ToString() ?? string.Empty : string.Empty;
                        string dns = sr.Properties["dNSHostName"]?.Count > 0 ? sr.Properties["dNSHostName"][0]?.ToString() ?? string.Empty : string.Empty;
                        if (string.IsNullOrWhiteSpace(cn) && string.IsNullOrWhiteSpace(dns)) continue;
                        node.Children.Add(new AdComputerNode { Name = cn, DnsHostName = dns });
                    }
                }
            }
        }

        private static int CountComputers(AdOuNode node)
        {
            int count = 0;
            foreach (object child in node.Children)
            {
                if (child is AdComputerNode) count++;
                else if (child is AdOuNode ou) count += ou.ComputerCount;
            }
            return count;
        }

        // ==================== 勾选级联 ====================

        private void OuCheck_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as CheckBox)?.DataContext is AdOuNode ou)
            {
                SetOuChecked(ou, ou.IsChecked);
            }
            UpdateSelectedCount();
        }

        private void ComputerCheck_Click(object sender, RoutedEventArgs e)
        {
            UpdateSelectedCount();
        }

        private static void SetOuChecked(AdOuNode ou, bool isChecked)
        {
            ou.IsChecked = isChecked;
            foreach (object child in ou.Children)
            {
                if (child is AdComputerNode computer) computer.IsChecked = isChecked;
                else if (child is AdOuNode childOu) SetOuChecked(childOu, isChecked);
            }
        }

        private void UpdateSelectedCount()
        {
            List<string> hosts = CollectChecked();
            lblSelected.Text = "已选 " + hosts.Count + " 台";
            btnOk.IsEnabled = hosts.Count > 0;
        }

        private List<string> CollectChecked()
        {
            List<string> hosts = new List<string>();
            foreach (AdOuNode root in _rootNodes)
            {
                CollectCheckedRecursive(root, hosts);
            }
            return hosts.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static void CollectCheckedRecursive(AdOuNode node, List<string> hosts)
        {
            foreach (object child in node.Children)
            {
                if (child is AdComputerNode computer && computer.IsChecked)
                {
                    string host = string.IsNullOrWhiteSpace(computer.DnsHostName) ? computer.Name : computer.DnsHostName;
                    if (!string.IsNullOrWhiteSpace(host)) hosts.Add(host.Trim());
                }
                else if (child is AdOuNode childOu)
                {
                    CollectCheckedRecursive(childOu, hosts);
                }
            }
        }

        // ==================== 操作按钮 ====================

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e) => await LoadAdAsync();

        private void BtnSelectAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (AdOuNode root in _rootNodes) SetOuChecked(root, true);
            UpdateSelectedCount();
        }

        private void BtnClearAll_Click(object sender, RoutedEventArgs e)
        {
            foreach (AdOuNode root in _rootNodes) SetOuChecked(root, false);
            UpdateSelectedCount();
        }

        private void BtnGpoGuide_Click(object sender, RoutedEventArgs e)
        {
            new AdGpoGuideWindow().ShowDialogCentered(this);
        }

        private async void BtnDiffReconcile_Click(object sender, RoutedEventArgs e)
        {
            pnlOuTree.Visibility = Visibility.Collapsed;
            pnlDiffReconcile.Visibility = Visibility.Visible;
            lblDiffStatus.Text = "正在从 AD 域控拉取计算机列表并与 CMDB 进行双向差量对账...";

            try
            {
                var assets = await _assetRepository.GetAllAssetsForReportAsync();
                var report = await AdReconciliationService.Instance.ReconcileAsync(assets);
                _lastReport = report;

                lblDiffMatchRate.Text = $"{report.MatchRate}%";
                lblDiffGhostCount.Text = $"{report.GhostCount}";
                lblDiffOrphanCount.Text = $"{report.OrphanCount}";
                lblDiffDriftCount.Text = $"{report.DriftCount}";
                lblDiffStaleCount.Text = $"{report.StaleCount}";

                dgvDiffItems.ItemsSource = report.Items;
                lblDiffStatus.Text = $"对账完成：共比对 {report.TotalAdComputers} 台 AD 计算机与 {report.TotalCmdbAssets} 条 CMDB 台账，发现差异 {report.Items.Count} 项。";
            }
            catch (Exception ex)
            {
                lblDiffStatus.Text = "对账发生异常: " + ex.Message;
                MessageBox.Show("差量对账异常: " + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnBackToTree_Click(object sender, RoutedEventArgs e)
        {
            pnlDiffReconcile.Visibility = Visibility.Collapsed;
            pnlOuTree.Visibility = Visibility.Visible;
        }

        private void BtnExportDiffExcel_Click(object sender, RoutedEventArgs e)
        {
            if (_lastReport == null || _lastReport.Items.Count == 0)
            {
                MessageBox.Show("当前无对账差异数据，请先执行【差量对账】。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var sfd = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "Excel 工作簿 (*.xlsx)|*.xlsx",
                FileName = $"AD与CMDB双向对账审计报告_{DateTime.Now:yyyyMMdd_HHmm}.xlsx"
            };

            if (sfd.ShowDialog() == true)
            {
                try
                {
                    AdReconciliationService.Instance.ExportReportToExcel(_lastReport, sfd.FileName);
                    MessageBox.Show("审计报告导出成功！已保存在：\n" + sfd.FileName, "导出完成", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("导出失败: " + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            SelectedHosts = CollectChecked();
            if (SelectedHosts.Count == 0)
            {
                MessageBox.Show("请先在左侧树中勾选至少一台计算机。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            DialogResult = true;
            Close();
        }
    }
}
