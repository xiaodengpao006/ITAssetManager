using System;
using System.Data;
using System.Threading.Tasks;
using System.Windows.Forms;
using Sunny.UI;

namespace ITAssetManager
{
    public partial class FormRecycleBin : UIForm
    {
        private readonly AssetRepository _assetRepository = new AssetRepository();

        public FormRecycleBin()
        {
            InitializeComponent();
        }

        private async void FormRecycleBin_Load(object sender, EventArgs e)
        {
            UITheme.ApplyTheme(this);
            UITheme.StyleDataGridView(dataGridView1);
            await LoadRecycleBinAsync();
        }

        private async Task LoadRecycleBinAsync()
        {
            try
            {
                btnRefresh.Enabled = false;

                DataTable dt = await Task.Run(() => _assetRepository.GetRecycleBinAssets());
                dataGridView1.DataSource = dt;
                dataGridView1.AutoResizeColumns(DataGridViewAutoSizeColumnsMode.DisplayedCells);
            }
            catch (Exception ex)
            {
                MessageBox.Show("回收站加载失败：" + ex.Message, "系统错误");
            }
            finally
            {
                btnRefresh.Enabled = true;
            }
        }

        private async void btnRestore_Click(object sender, EventArgs e)
        {
            if (dataGridView1.CurrentRow == null)
            {
                MessageBox.Show("请先选中要恢复的设备！", "提示");
                return;
            }

            string swNo = dataGridView1.CurrentRow.Cells["资产编号"].Value?.ToString() ?? "";

            if (MessageBox.Show($"确定要恢复设备【{swNo}】吗？", "恢复确认",
                                MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                try
                {
                    int rows = await Task.Run(() => _assetRepository.RestoreAsset(swNo));
                    if (rows > 0)
                    {
                        SqlHelper.WriteLog(swNo, "恢复设备", "从回收站恢复设备", CurrentUser.RealName ?? "IT管理员");
                        MessageBox.Show("设备已恢复！", "成功");
                        await LoadRecycleBinAsync();
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show("恢复失败：" + ex.Message, "系统错误");
                }
            }
        }

        private async void btnPurge_Click(object sender, EventArgs e)
        {
            if (dataGridView1.CurrentRow == null)
            {
                MessageBox.Show("请先选中要彻底删除的设备！", "提示");
                return;
            }

            string swNo = dataGridView1.CurrentRow.Cells["资产编号"].Value?.ToString() ?? "";

            DialogResult result = MessageBox.Show(
                $"确定要彻底删除设备【{swNo}】吗？\n此操作不可恢复，将同时清除该设备的历史日志！",
                "彻底删除确认",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (result == DialogResult.Yes)
            {
                try
                {
                    int rows = await Task.Run(() => _assetRepository.PurgeAsset(swNo));
                    if (rows > 0)
                    {
                        SqlHelper.WriteLog(swNo, "彻底删除", "从回收站彻底删除设备", CurrentUser.RealName ?? "IT管理员");
                        MessageBox.Show("设备已彻底删除！", "成功");
                        await LoadRecycleBinAsync();
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show("彻底删除失败：" + ex.Message, "系统错误");
                }
            }
        }

        private async void btnRefresh_Click(object sender, EventArgs e)
        {
            await LoadRecycleBinAsync();
        }

        private void btnClose_Click(object sender, EventArgs e)
        {
            this.Close();
        }
    }
}
