using Microsoft.Data.SqlClient;
using Sunny.UI;
using System;
using System.Collections.Generic;
using System.Data;
using System.Windows.Forms;

namespace ITAssetManager
{
    public partial class Form3 : UIForm
    {
        // 保存传进来的资产编号
        string editSwNo = "";

        public Form3(string swNo)
        {
            InitializeComponent();
            UITheme.ApplyTheme(this); // 🌟 加在这一行！[cite: 8]
            UITheme.StyleCard(pnlCard); // 白色圆角表单卡片
            editSwNo = swNo;
        }

        // 🌟 1. 窗口加载时，直接调用写好的 LoadAssetData 方法！
        private async void Form3_Load(object sender, EventArgs e)
        {
            // 所有下拉框统一从数据库加载真实选项（与主界面筛选口径一致），失败时兜底常用选项
            await ComboHelper.LoadOptionsAsync(cmbSite, "Site", new[] { "BGX", "TRP", "BPS" });
            await ComboHelper.LoadOptionsAsync(cmbDepartment, "Department", new[] { "ADM", "ICT", "ME", "PROD", "QA", "WH" });
            await ComboHelper.LoadOptionsAsync(cmbDeviceType, "Device_Type", new[] { "Desktop", "Laptop", "Monitor", "Server" });
            await ComboHelper.LoadOptionsAsync(cmbAntivirus, "Antivirus", new[] { "ESET", "CheckPoint" });
            await ComboHelper.LoadOptionsAsync(cmbStatus, "STATUS", new[] { "In Use", "In Stock", "Spare", "In Repair", "Borrowed", "Retired" });

            if (!string.IsNullOrEmpty(editSwNo))
            {
                LoadAssetData(editSwNo);
            }
        }

        private readonly AssetRepository _assetRepository = new AssetRepository();

        // 🌟 2. 确认修改按钮事件（利用智能补全与强类型，零字符串拼写风险）
        private async void button1_Click(object sender, EventArgs e)
        {
            Asset? oldAsset = await _assetRepository.GetAssetBySwNoAsync(editSwNo);

            if (oldAsset == null)
            {
                MessageBox.Show("错误：未找到该设备记录！", "提示");
                return;
            }

            List<string> changeList = new List<string>();

            if (oldAsset.OwnerName != txtOwnerCN.Text.Trim()) changeList.Add($"姓名:[{oldAsset.OwnerName}]->[{txtOwnerCN.Text.Trim()}]");
            if (oldAsset.Department != cmbDepartment.Text.Trim()) changeList.Add($"部门:[{oldAsset.Department}]->[{cmbDepartment.Text.Trim()}]");
            if (oldAsset.Status != cmbStatus.Text.Trim()) changeList.Add($"状态:[{oldAsset.Status}]->[{cmbStatus.Text.Trim()}]");
            if (oldAsset.Model != txtModel.Text.Trim()) changeList.Add($"型号:[{oldAsset.Model}]->[{txtModel.Text.Trim()}]");

            string logDetails = changeList.Count > 0
                ? $"{oldAsset.DeviceTag} 修改项：" + string.Join("; ", changeList)
                : $"{oldAsset.DeviceTag} 未修改任何内容";

            // 构建新的强类型 Asset 对象
            Asset newAsset = new Asset
            {
                SwNo = editSwNo,
                Site = cmbSite.Text,
                Department = cmbDepartment.Text,
                DeviceType = cmbDeviceType.Text,
                Brand = txtBrand.Text.Trim(),
                Model = txtModel.Text.Trim(),
                OwnerName = txtOwnerCN.Text.Trim(),
                HostSN = txtHostSN.Text.Trim(),
                HostName = txtHostName.Text.Trim(),
                Processor = txtCPU.Text.Trim(),
                RAM = txtRAM.Text.Trim(),
                HardDisk = txtDisk.Text.Trim(),
                OS = txtOS.Text.Trim(),
                Antivirus = cmbAntivirus.Text,
                Status = cmbStatus.Text
            };

            button1.Enabled = false;

            try
            {
                bool success = await _assetRepository.UpdateAssetAsync(
                    newAsset,
                    logDetails,
                    CurrentUser.RealName ?? "IT管理员"
                );

                if (success)
                {
                    MessageBox.Show("所有设备信息修改成功！", "成功");
                    this.Close();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("修改失败，原因：" + ex.Message, "系统错误");
            }
            finally
            {
                button1.Enabled = true;
            }
        }

        // 🌟 4. 从数据库加载资产强类型对象并直接绑定到控件
        private async void LoadAssetData(string swNo)
        {
            Asset? asset = await _assetRepository.GetAssetBySwNoAsync(swNo);

            if (asset != null)
            {
                txtSWNo.Text = asset.SwNo;
                txtHostSN.Text = asset.HostSN;
                txtOwnerCN.Text = asset.OwnerName;
                txtBrand.Text = asset.Brand;
                txtHostName.Text = asset.HostName;
                txtModel.Text = asset.Model;
                txtCPU.Text = asset.Processor;
                txtRAM.Text = asset.RAM;
                txtDisk.Text = asset.HardDisk;
                txtOS.Text = asset.OS;

                SetComboValue(cmbSite, asset.Site);
                SetComboValue(cmbDepartment, asset.Department);
                SetComboValue(cmbDeviceType, asset.DeviceType);
                SetComboValue(cmbAntivirus, asset.Antivirus);
                SetComboValue(cmbStatus, asset.Status);
            }
        }
        /// <summary>
        /// 下拉框防置空赋值辅助函数
        /// </summary>
        private void SetComboValue(ComboBox cmb, object dbValue)
        {
            if (dbValue == null || dbValue == DBNull.Value) return;

            string val = dbValue.ToString()?.Trim() ?? "";
            if (string.IsNullOrEmpty(val)) return;

            if (!cmb.Items.Contains(val))
            {
                cmb.Items.Add(val);
            }
            cmb.Text = val;
        }
    }
}