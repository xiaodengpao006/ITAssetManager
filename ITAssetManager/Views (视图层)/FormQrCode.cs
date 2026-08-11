using Microsoft.Data.SqlClient;
using QRCoder;
using System;
using System.Data;
using System.Drawing;
using System.Drawing.Printing;
using System.Windows.Forms;

namespace ITAssetManager
{
    public partial class FormQrCode : Form
    {
        private string swNo;
        private Bitmap generatedLabelBitmap; // 存储合成好的标签图片

        public FormQrCode(string targetSwNo)
        {
            InitializeComponent();
            this.swNo = targetSwNo;
            this.Text = $"资产标签卡片 - [{swNo}]";
            this.StartPosition = FormStartPosition.CenterParent;
            this.Width = 680;
            this.Height = 480;

            // 🌟 与全应用统一主题（此前该窗体未应用）
            UITheme.ApplyTheme(this);
        }

        private void FormQrCode_Load(object sender, EventArgs e)
        {
            GenerateAssetLabel();
        }

        // 🌟 1. 生成二维码并合成“IT 资产标签卡片”
        private void GenerateAssetLabel()
        {
            string sql = "SELECT SW_No, Model, [Host_SN], Owner_Chinese_Name, Department FROM Assets_Master WHERE SW_No = @swNo";
            DataTable dt = SqlHelper.ExecuteTable(sql, new SqlParameter("@swNo", swNo));

            if (dt == null || dt.Rows.Count == 0)
            {
                MessageBox.Show("未找到该设备的数据，无法生成标签！", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            DataRow row = dt.Rows[0];
            string model = row["Model"]?.ToString() ?? "未填写";
            string sn = row["Host_SN"]?.ToString() ?? "未填写";
            string owner = row["Owner_Chinese_Name"]?.ToString() ?? "未指定";
            string dept = row["Department"]?.ToString() ?? "未指定";

            // 释放旧画板内存
            if (generatedLabelBitmap != null)
            {
                generatedLabelBitmap.Dispose();
                generatedLabelBitmap = null;
            }

            Bitmap qrBitmap = null;
            using (QRCodeGenerator qrGenerator = new QRCodeGenerator())
            using (QRCodeData qrCodeData = qrGenerator.CreateQrCode($"资产编号:{swNo}\n序列号:{sn}\n姓名:{owner}\n部门:{dept}", QRCodeGenerator.ECCLevel.Q))
            using (QRCode qrCode = new QRCode(qrCodeData))
            {
                qrBitmap = qrCode.GetGraphic(6);
            }

            Bitmap canvas = new Bitmap(600, 320);
            using (Graphics g = Graphics.FromImage(canvas))
            using (Pen borderPen = new Pen(Color.Navy, 4))
            using (Font headerFont = new Font("Microsoft YaHei", 16, FontStyle.Bold))
            using (Font labelFont = new Font("Microsoft YaHei", 12, FontStyle.Regular))
            using (Font boldFont = new Font("Microsoft YaHei", 12, FontStyle.Bold))
            {
                g.Clear(Color.White);
                g.DrawRectangle(borderPen, 10, 10, 580, 300);
                g.FillRectangle(Brushes.Navy, 10, 10, 580, 50);
                g.DrawString("BGX IT 固定资产标识卡", headerFont, Brushes.White, 160, 20);

                if (qrBitmap != null)
                {
                    g.DrawImage(qrBitmap, 25, 75, 200, 200);
                    qrBitmap.Dispose();
                }

                int startX = 240;
                int startY = 85;
                int lineHeight = 40;

                g.DrawString("资产编号：", boldFont, Brushes.Black, startX, startY);
                g.DrawString(swNo, labelFont, Brushes.DarkBlue, startX + 90, startY);

                g.DrawString("设备型号：", boldFont, Brushes.Black, startX, startY + lineHeight);
                g.DrawString(model, labelFont, Brushes.Black, startX + 90, startY + lineHeight);

                g.DrawString("序 列 号：", boldFont, Brushes.Black, startX, startY + lineHeight * 2);
                g.DrawString(sn, labelFont, Brushes.Black, startX + 90, startY + lineHeight * 2);

                g.DrawString("责 任 人：", boldFont, Brushes.Black, startX, startY + lineHeight * 3);
                g.DrawString($"{owner} ({dept})", labelFont, Brushes.Black, startX + 90, startY + lineHeight * 3);
            }

            generatedLabelBitmap = canvas;
            picLabelPreview.Image = generatedLabelBitmap;
            picLabelPreview.SizeMode = PictureBoxSizeMode.Zoom;
        }

        // 🌟 2. 导出/保存为 PNG 图片
        private void btnSaveImage_Click(object sender, EventArgs e)
        {
            if (generatedLabelBitmap == null) return;

            SaveFileDialog sfd = new SaveFileDialog();
            sfd.Filter = "PNG 图片 (*.png)|*.png";
            sfd.FileName = $"资产标签_{swNo}.png";

            if (sfd.ShowDialog() == DialogResult.OK)
            {
                generatedLabelBitmap.Save(sfd.FileName, System.Drawing.Imaging.ImageFormat.Png);
                MessageBox.Show("资产标签图片保存成功！", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        // 🌟 3.【新增核心】一键复制标签图片到系统剪贴板
        private void btnCopy_Click(object sender, EventArgs e)
        {
            if (generatedLabelBitmap == null) return;

            Clipboard.SetImage(generatedLabelBitmap);
            MessageBox.Show("标签图片已成功复制到剪贴板！\n你可以直接在微信/钉钉/Word 中按 Ctrl + V 粘贴。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // 🌟 4.【优化核心】调用选择打印机对话框，直接发送至指定标签打印机
        private void btnPrint_Click(object sender, EventArgs e)
        {
            if (generatedLabelBitmap == null) return;

            PrintDocument pd = new PrintDocument();
            pd.OriginAtMargins = false;

            // 绘制页面打印事件
            pd.PrintPage += (s, ev) =>
            {
                // 自动适应纸张边界大小并居中打印
                Rectangle bounds = ev.MarginBounds;
                float scale = Math.Min((float)bounds.Width / generatedLabelBitmap.Width, (float)bounds.Height / generatedLabelBitmap.Height);
                int printWidth = (int)(generatedLabelBitmap.Width * scale);
                int printHeight = (int)(generatedLabelBitmap.Height * scale);

                int x = bounds.Left + (bounds.Width - printWidth) / 2;
                int y = bounds.Top + (bounds.Height - printHeight) / 2;

                ev.Graphics.DrawImage(generatedLabelBitmap, x, y, printWidth, printHeight);
            };

            // 🌟 弹出打印机选择框
            PrintDialog printDlg = new PrintDialog();
            printDlg.Document = pd;
            printDlg.AllowSomePages = false;

            if (printDlg.ShowDialog() == DialogResult.OK)
            {
                try
                {
                    pd.Print(); // 直接向用户选中的指定打印机输出打印
                }
                catch (Exception ex)
                {
                    MessageBox.Show("打印过程发生错误：" + ex.Message, "系统错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        // 🌟 5.【可选】打印预览
        private void btnPreview_Click(object sender, EventArgs e)
        {
            if (generatedLabelBitmap == null) return;

            PrintDocument pd = new PrintDocument();
            pd.PrintPage += (s, ev) =>
            {
                ev.Graphics.DrawImage(generatedLabelBitmap, 20, 20, 560, 300);
            };

            PrintPreviewDialog previewDialog = new PrintPreviewDialog();
            previewDialog.Document = pd;
            previewDialog.ShowDialog();
        }
    }
}