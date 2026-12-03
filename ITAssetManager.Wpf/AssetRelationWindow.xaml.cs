using System;
using System.Collections.Generic;
using System.Data;
using System.Windows;
using System.Windows.Input;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 资产关联 (CMDB)：为选中资产建立/解除与其它资产的关联关系（如 主机→显示器、终端→交换机端口）。
    /// 双向展示（出向/入向），添加时校验两边资产都存在、不重复、不自关联，并写资产履历。
    /// </summary>
    public partial class AssetRelationWindow : Window
    {
        private static readonly string[] RelationTypes = { "主机-显示器", "网络连接", "机柜配套", "外设配件", "软件绑定", "其他" };

        private readonly AssetRepository _assetRepository = new();
        private string _swNo;
        private string _lookupSwNo = "";
        private string _lookupInfo = "";

        public AssetRelationWindow(string swNo)
        {
            InitializeComponent();
            GridLayoutStore.Register(this);
            _swNo = swNo;
            cmbType.ItemsSource = RelationTypes;
            cmbType.SelectedIndex = 0;
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            lblSwNo.Text = _swNo;
            try
            {
                var target = await _assetRepository.GetAssetBySwNoAsync(_swNo);
                lblOwner.Text = target != null
                    ? $"{(string.IsNullOrWhiteSpace(target.OwnerName) ? "未分配" : target.OwnerName)} · {target.Department}"
                    : "未登记";
            }
            catch
            {
                lblOwner.Text = "未登记";
            }
            await LoadRelationsAsync();
        }

        private async System.Threading.Tasks.Task LoadRelationsAsync()
        {
            try
            {
                DataTable dt = await _assetRepository.GetAssetRelationsAsync(_swNo);
                List<RelationItem> rows = new();
                if (dt != null)
                {
                    foreach (DataRow row in dt.Rows)
                    {
                        rows.Add(new RelationItem
                        {
                            RelationId = Convert.ToInt32(row["Relation_ID"]),
                            Direction = row["方向"]?.ToString() ?? "",
                            RelatedSwNo = row["资产编号"]?.ToString() ?? "",
                            AssetName = row["名称"]?.ToString() ?? "",
                            DeviceType = row["设备类型"]?.ToString() ?? "",
                            OwnerName = row["使用人"]?.ToString() ?? "",
                            Department = row["部门"]?.ToString() ?? "",
                            RelationType = row["关联类型"]?.ToString() ?? "",
                            Remark = row["备注"]?.ToString() ?? ""
                        });
                    }
                }
                dgv.ItemsSource = rows;
            }
            catch (Exception ex)
            {
                MessageBox.Show("加载关联失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void TxtRelatedSwNo_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                BtnLookup_Click(sender, e);
            }
        }

        private async void BtnLookup_Click(object sender, RoutedEventArgs e)
        {
            string input = txtRelatedSwNo.Text.Trim();
            if (string.IsNullOrEmpty(input))
            {
                lblLookup.Text = "请输入关联资产的资产编号。";
                btnAdd.IsEnabled = false;
                return;
            }

            try
            {
                Asset? asset = await _assetRepository.GetAssetBySwNoAsync(input);
                if (asset == null)
                {
                    lblLookup.Text = $"未找到资产编号【{input}】，请确认已入库。";
                    _lookupSwNo = "";
                    _lookupInfo = "";
                    btnAdd.IsEnabled = false;
                    return;
                }

                _lookupSwNo = asset.SwNo;
                _lookupInfo = $"【{asset.SwNo}】{asset.OwnerName} · {asset.DeviceType} · {asset.Status}";
                lblLookup.Text = _lookupInfo + "　（可添加关联）";
                btnAdd.IsEnabled = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show("查询失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnAdd_Click(object sender, RoutedEventArgs e)
        {
            if (!CurrentUser.CanEditAssets)
            {
                MessageBox.Show("当前账号为只读权限，无法新增资产关联。", "权限不足", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (string.IsNullOrEmpty(_lookupSwNo))
            {
                MessageBox.Show("请先查询并确认关联资产。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string type = cmbType.SelectedItem?.ToString() ?? "其他";
            string remark = "";

            btnAdd.IsEnabled = false;
            try
            {
                string? error = await _assetRepository.AddAssetRelationAsync(_swNo, _lookupSwNo, type, remark, CurrentUser.RealName ?? "Admin");
                if (error != null)
                {
                    MessageBox.Show(error, "无法添加关联", MessageBoxButton.OK, MessageBoxImage.Warning);
                    btnAdd.IsEnabled = true;
                    return;
                }

                txtRelatedSwNo.Clear();
                lblLookup.Text = "";
                _lookupSwNo = "";
                await LoadRelationsAsync();
            }
            catch (Exception ex)
            {
                AppLogger.Error("AssetRelationWindow.BtnAdd_Click", ex);
                MessageBox.Show("添加关联失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
                btnAdd.IsEnabled = !string.IsNullOrEmpty(_lookupSwNo);
            }
        }

        private async void BtnRemove_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is not RelationItem item) return;

            if (MessageBox.Show($"确定解除与【{item.RelatedSwNo}】的关联（{item.RelationType}）吗？",
                    "解除关联", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                await _assetRepository.RemoveAssetRelationAsync(item.RelationId, CurrentUser.RealName ?? "Admin");
                await LoadRelationsAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show("解除关联失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        public class RelationItem
        {
            public int RelationId { get; set; }
            public string Direction { get; set; } = "";
            public string RelatedSwNo { get; set; } = "";
            public string AssetName { get; set; } = "";
            public string DeviceType { get; set; } = "";
            public string OwnerName { get; set; } = "";
            public string Department { get; set; } = "";
            public string RelationType { get; set; } = "";
            public string Remark { get; set; } = "";
        }
    }
}