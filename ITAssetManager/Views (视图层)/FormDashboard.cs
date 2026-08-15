using System;
using System.Data;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Forms.DataVisualization.Charting;
using Sunny.UI;

namespace ITAssetManager
{
    public partial class FormDashboard : UIForm
    {
        private readonly AssetRepository _assetRepository = new AssetRepository();

        // 图表渲染版本号：防止快速切换维度/图表类型时旧数据覆盖新选择
        private int _chartVersion;

        public FormDashboard()
        {
            InitializeComponent();
        }

        private async void FormDashboard_Load(object sender, EventArgs e)
        {
            UITheme.ApplyTheme(this);

            // KPI 卡片圆角
            UITheme.RoundedCorners(lblCardTotal, 10);
            UITheme.RoundedCorners(lblCardInUse, 10);
            UITheme.RoundedCorners(lblCardInStock, 10);
            UITheme.RoundedCorners(lblCardRetired, 10);

            // 默认选中第一个维度与图表类型
            cmbAnalyze.SelectedIndex = 0;
            cmbChartType.SelectedIndex = 0;

            await LoadDashboardAsync();
        }

        private async Task LoadDashboardAsync()
        {
            try
            {
                btnRefresh.Enabled = false;
                lblCardTotal.Text = "总资产：加载中...";

                DataTable kpi = await Task.Run(() => _assetRepository.GetKpiStatistics());

                if (kpi.Rows.Count > 0)
                {
                    DataRow row = kpi.Rows[0];
                    lblCardTotal.Text = $"总资产：{row["Total"]} 台";
                    lblCardInUse.Text = $"在用：{row["InUseCount"]} 台";
                    lblCardInStock.Text = $"闲置：{row["InStockCount"]} 台";
                    lblCardRetired.Text = $"报废：{row["RetiredCount"]} 台";
                }

                RenderChart();
            }
            catch (Exception ex)
            {
                MessageBox.Show("图表数据加载失败：" + ex.Message, "系统错误");
            }
            finally
            {
                btnRefresh.Enabled = true;
            }
        }

        /// <summary>根据当前选中的维度与图表类型渲染图表</summary>
        private async void RenderChart()
        {
            int version = ++_chartVersion;
            try
            {
                string dimension = cmbAnalyze.SelectedItem?.ToString() ?? "状态";
                string chartType = cmbChartType.SelectedItem?.ToString() ?? "饼图";

                DataTable dt = await Task.Run(() => _assetRepository.GetDashboardData(dimension));

                // 🌟 期间又切换了维度/图表类型则丢弃本次过期结果
                if (version != _chartVersion) return;

                chartStatus.Series.Clear();
                chartStatus.ChartAreas.Clear();
                chartStatus.Legends.Clear();
                chartStatus.Titles.Clear();

                if (dt == null || dt.Rows.Count == 0)
                {
                    chartStatus.Titles.Add("暂无数据，请先录入资产");
                    return;
                }

                chartStatus.ChartAreas.Add(new ChartArea("main"));

                bool isPie = chartType == "饼图";

                Series series = new Series(dimension)
                {
                    ChartType = isPie ? SeriesChartType.Pie : SeriesChartType.Column,
                    IsValueShownAsLabel = true,
                    BorderWidth = 2,
                    BorderColor = System.Drawing.Color.White
                };

                if (isPie)
                {
                    chartStatus.Legends.Add(new Legend("legend") { Docking = Docking.Bottom });
                    series.Legend = "legend";
                    series.Font = new System.Drawing.Font("Microsoft YaHei UI", 9F);
                    series.LabelForeColor = System.Drawing.Color.FromArgb(51, 51, 51);
                }
                else
                {
                    chartStatus.ChartAreas["main"].AxisX.LabelStyle.Font = new System.Drawing.Font("Microsoft YaHei UI", 9F);
                    chartStatus.ChartAreas["main"].AxisX.IsLabelAutoFit = true;
                    series.Font = new System.Drawing.Font("Microsoft YaHei UI", 9F);
                    series.LabelForeColor = System.Drawing.Color.FromArgb(67, 56, 202);
                }

                foreach (DataRow row in dt.Rows)
                {
                    series.Points.AddXY(row["Label"].ToString(), Convert.ToDouble(row["Cnt"]));
                }

                chartStatus.Series.Add(series);
                chartStatus.Invalidate();
            }
            catch (Exception ex)
            {
                MessageBox.Show("图表渲染失败：" + ex.Message, "系统错误");
            }
        }

        private void cmbAnalyze_SelectedIndexChanged(object sender, EventArgs e)
        {
            RenderChart();
        }

        private void cmbChartType_SelectedIndexChanged(object sender, EventArgs e)
        {
            RenderChart();
        }

        private async void btnRefresh_Click(object sender, EventArgs e)
        {
            await LoadDashboardAsync();
        }

        private void btnClose_Click(object sender, EventArgs e)
        {
            this.Close();
        }
    }
}
