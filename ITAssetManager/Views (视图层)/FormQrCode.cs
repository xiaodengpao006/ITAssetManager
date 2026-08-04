using Microsoft.Data.SqlClient;
using QRCoder;
using Sunny.UI;
using System;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.Drawing.Text;
using System.Windows.Forms;

namespace ITAssetManager
{
    public partial class FormQrCode : UIForm
    {
        private string swNo;
        private Bitmap generatedLabelBitmap;

        public FormQrCode(string targetSwNo)
        {
            InitializeComponent();
            UITheme.ApplyTheme(this); // 🌟 加在这一行！[cite: 14]

            this.swNo = targetSwNo;
            this.Text = $"资产标签卡片 - [{swNo}]";
            this.StartPosition = FormStartPosition.CenterParent;
            this.Width = 650;
            this.Height = 450;

            // 绑定窗口关闭事件，释放 GDI 内存
            this.FormClosing += FormQrCode_FormClosing;
        }

        private void FormQrCode_Load(object sender, EventArgs e)
        {
            GenerateAssetLabel();
        }

        private void GenerateAssetLabel()
        {
            try
            {
                string sql = "SELECT SW_No, Model, Host_SN, Owner_Chinese_Name, Department FROM Assets_Master WHERE SW_No = @swNo";
                DataTable dt = SqlHelper.ExecuteTable(sql, new SqlParameter("@swNo", swNo));

                if (dt == null || dt.Rows.Count == 0)
                {
                    MessageBox.Show("未找到该设备的数据，无法生成标签！", "错误");
                    return;
                }

                DataRow row = dt.Rows[0];
                string model = row["Model"]?.ToString() ?? "未填写";
                string sn = row["Host_SN"]?.ToString() ?? "未填写";
                string owner = row["Owner_Chinese_Name"]?.ToString() ?? "未指定";
                string dept = row["Department"]?.ToString() ?? "未指定";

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
                using (Font headerFont = new Font("微软雅黑", 16, FontStyle.Bold))
                using (Font labelFont = new Font("微软雅黑", 12, FontStyle.Regular))
                using (Font boldFont = new Font("微软雅黑", 12, FontStyle.Bold))
                {
                    // 🌟 开启抗锯齿，使生成的标签字体和图像非常平滑清晰
                    g.SmoothingMode = SmoothingMode.HighQuality;
                    g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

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
            catch (Exception ex)
            {
                MessageBox.Show("生成标签卡片失败：" + ex.Message, "报错");
            }
        }

        private void btnSaveImage_Click(object sender, EventArgs e)
        {
            if (generatedLabelBitmap == null) return;

            SaveFileDialog sfd = new SaveFileDialog();
            sfd.Filter = "PNG 图片 (*.png)|*.png";
            sfd.FileName = $"资产标签_{swNo}.png";

            if (sfd.ShowDialog() == DialogResult.OK)
            {
                generatedLabelBitmap.Save(sfd.FileName, System.Drawing.Imaging.ImageFormat.Png);
                MessageBox.Show("资产标签图片保存成功！", "成功");
            }
        }

        private void btnPrint_Click(object sender, EventArgs e)
        {
            if (generatedLabelBitmap == null) return;

            PrintDocument pd = new PrintDocument();
            pd.PrintPage += (s, ev) =>
            {
                // 🌟 动态计算打印区域（MarginBounds），适应各类标签打印机与纸张，防止切边
                Rectangle margin = ev.MarginBounds;
                float scale = Math.Min((float)margin.Width / generatedLabelBitmap.Width, (float)margin.Height / generatedLabelBitmap.Height);
                int w = (int)(generatedLabelBitmap.Width * scale);
                int h = (int)(generatedLabelBitmap.Height * scale);
                int x = margin.Left + (margin.Width - w) / 2;
                int y = margin.Top + (margin.Height - h) / 2;

                ev.Graphics.DrawImage(generatedLabelBitmap, x, y, w, h);
            };

            PrintPreviewDialog previewDialog = new PrintPreviewDialog();
            previewDialog.Document = pd;
            previewDialog.ShowDialog();
        }

        private void FormQrCode_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (generatedLabelBitmap != null)
            {
                generatedLabelBitmap.Dispose();
                generatedLabelBitmap = null;
            }
        }
    }
}