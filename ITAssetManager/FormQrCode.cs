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
            this.Width = 650;
            this.Height = 450;
        }

        private void FormQrCode_Load(object sender, EventArgs e)
        {
            GenerateAssetLabel();
        }

        // 🌟 1. 生成二维码并合成“IT 资产标签卡片”
        private void GenerateAssetLabel()
        {
            // 1. 空值防崩溃保护：先查数据
            string sql = "SELECT SW_No, Model, [Host_SN], Owner_Chinese_Name, Department FROM Assets_Master WHERE SW_No = @swNo";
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

            // 2. 释放上一次生成的旧 Bitmap 内存（如果有的话）
            if (generatedLabelBitmap != null)
            {
                generatedLabelBitmap.Dispose();
                generatedLabelBitmap = null;
            }

            // 3. 使用 using 自动释放二维码生成器的内存
            Bitmap qrBitmap = null;
            using (QRCodeGenerator qrGenerator = new QRCodeGenerator())
            using (QRCodeData qrCodeData = qrGenerator.CreateQrCode($"资产编号:{swNo}\n序列号:{sn}\n责任人:{owner}\n部门:{dept}", QRCodeGenerator.ECCLevel.Q))
            using (QRCode qrCode = new QRCode(qrCodeData))
            {
                qrBitmap = qrCode.GetGraphic(6);
            }

            // 4. 创建画板并绘制标签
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

                // 绘制二维码并释放临时 qrBitmap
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

        // 🌟 2. 保存标签卡片为 PNG 图片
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

        // 🌟 3. 调用系统打印机直接打印标签
        private void btnPrint_Click(object sender, EventArgs e)
        {
            if (generatedLabelBitmap == null) return;

            PrintDocument pd = new PrintDocument();
            pd.PrintPage += (s, ev) =>
            {
                // 将标签调整到打印页面合适尺寸输出
                ev.Graphics.DrawImage(generatedLabelBitmap, 50, 50, 500, 267);
            };

            PrintPreviewDialog previewDialog = new PrintPreviewDialog();
            previewDialog.Document = pd;
            previewDialog.ShowDialog();
        }
    }
}