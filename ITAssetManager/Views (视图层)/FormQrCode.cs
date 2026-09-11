using QRCoder;
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.Drawing.Text;
using System.Windows.Forms;

namespace ITAssetManager
{
    public partial class FormQrCode : Form
    {
        private string swNo;
        private Bitmap? generatedLabelBitmap; // 存储合成好的标签图片
        private string qrContent = "";        // 二维码实际编码内容（供复制）

        private readonly AssetRepository _assetRepository = new AssetRepository();
        private bool ready; // 控件初始化完成后才响应尺寸切换

        // 可打印标签尺寸（像素，300 DPI 下对应常见标签纸）
        private static readonly (string Name, int Width, int Height)[] LabelSizes =
        {
            ("标准 60×40mm", 1200, 800),
            ("大号 80×60mm", 1500, 1000),
            ("小号 40×30mm", 800, 540),
        };

        public FormQrCode(string targetSwNo)
        {
            InitializeComponent();
            this.swNo = targetSwNo;
            this.Text = $"资产标签卡片 - [{swNo}]";
            this.StartPosition = FormStartPosition.CenterParent;

            // 🌟 与全应用统一主题（此前该窗体未应用）
            UITheme.ApplyTheme(this);
            UITheme.StyleCard(pnlCard); // 白色圆角卡片

            foreach (var item in LabelSizes)
            {
                cmbLabelSize.Items.Add(item.Name);
            }
            cmbLabelSize.SelectedIndex = 0;
            ready = true;
        }

        private async void FormQrCode_Load(object sender, EventArgs e)
        {
            await GenerateAssetLabel();
        }

        private void cmbLabelSize_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (!ready) return;
            if (cmbLabelSize.SelectedIndex >= 0)
            {
                _ = GenerateAssetLabel();
            }
        }

        /// <summary>
        /// 读取字段：空值统一回退为占位文案
        /// </summary>
        private static string Field(DataRow row, string column, string fallback)
        {
            string? val = row[column]?.ToString()?.Trim();
            return string.IsNullOrEmpty(val) ? fallback : val;
        }

        // 🌟 1. 生成二维码并合成“IT 资产标签卡片”
        private async Task GenerateAssetLabel()
        {
            DataRow? row = await _assetRepository.GetAssetLabelAsync(swNo);

            if (row == null)
            {
                MessageBox.Show("未找到该设备的数据，无法生成标签！", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            string model = Field(row, "Model", "未填写");
            string brand = Field(row, "Brand", "未填写");
            string sn = Field(row, "Host_SN", "未填写");
            string hostName = Field(row, "Host_Name", "未填写");
            string owner = Field(row, "Owner_Chinese_Name", "未指定");
            string dept = Field(row, "Department", "未指定");
            string site = Field(row, "Site", "未指定");
            string status = Field(row, "STATUS", "在用");

            string deviceModel = (brand == "未填写" ? "" : brand + " ").TrimEnd() + model;

            qrContent = $"资产编号:{swNo}\n设备型号:{deviceModel}\n序列号:{sn}\n责任人:{owner}\n部门:{dept}\n厂区:{site}\n状态:{status}";

            (string _, int width, int height) = LabelSizes[Math.Max(0, cmbLabelSize.SelectedIndex)];

            // 释放旧画板内存
            if (generatedLabelBitmap != null)
            {
                generatedLabelBitmap.Dispose();
                generatedLabelBitmap = null;
            }

            Bitmap? qrBitmap = null;
            using (QRCodeGenerator qrGenerator = new QRCodeGenerator())
            using (QRCodeData qrCodeData = qrGenerator.CreateQrCode(qrContent, QRCodeGenerator.ECCLevel.Q))
            using (QRCode qrCode = new QRCode(qrCodeData))
            {
                qrBitmap = qrCode.GetGraphic(10, Color.FromArgb(15, 23, 42), Color.White, true);
            }

            Bitmap canvas = new Bitmap(width, height);
            using (Graphics g = Graphics.FromImage(canvas))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.Clear(Color.White);

                // 整体按基准 1200×800 等比缩放
                float s = width / 1200f;
                int m = (int)(60 * s);            // 外边距
                int headerH = (int)(150 * s);     // 头部带高
                int qrSize = (int)(380 * s);      // 二维码区边长
                int rowH = (int)(104 * s);        // 信息行高
                int rightX = m + qrSize + (int)(48 * s);

                var fonts = new List<Font>();

                // ===== 顶部品牌渐变带 =====
                using (LinearGradientBrush headerBrush = new LinearGradientBrush(
                    new Rectangle(0, 0, width, headerH), UITheme.Primary, Color.FromArgb(67, 56, 202), 90F))
                {
                    g.FillRectangle(headerBrush, 0, 0, width, headerH);
                }

                // BGX 白色 Logo 块
                int badge = (int)(84 * s);
                int badgeY = (headerH - badge) / 2;
                g.FillRectangle(Brushes.White, m, badgeY, badge, badge);
                Font fLogo = new Font("Microsoft YaHei UI", (int)(34 * s), FontStyle.Bold);
                fonts.Add(fLogo);
                using (StringFormat sf = new StringFormat
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center
                })
                {
                    g.DrawString("BGX", fLogo, new SolidBrush(UITheme.Primary),
                        new RectangleF(m, badgeY, badge, badge), sf);
                }

                // 标题 + 副标题
                int titleX = m + badge + (int)(40 * s);
                Font fTitle = new Font("Microsoft YaHei UI", (int)(44 * s), FontStyle.Bold);
                Font fSub = new Font("Microsoft YaHei UI", (int)(18 * s), FontStyle.Regular);
                fonts.Add(fTitle);
                fonts.Add(fSub);
                using (SolidBrush whiteBrush = new SolidBrush(Color.White))
                {
                    g.DrawString("IT 固定资产标识卡", fTitle, whiteBrush, titleX, (int)(30 * s));
                }
                using (SolidBrush lightBrush = new SolidBrush(Color.FromArgb(224, 231, 255)))
                {
                    g.DrawString("BGX ASSET MANAGEMENT SYSTEM · 扫码查验", fSub, lightBrush, titleX, (int)(84 * s));
                }

                // 状态徽章
                Color statusBg, statusFg;
                switch (status)
                {
                    case "库存": statusBg = UITheme.StatusInStockBg; statusFg = UITheme.StatusInStockFg; break;
                    case "备用": statusBg = UITheme.StatusSpareBg; statusFg = UITheme.StatusSpareFg; break;
                    case "维修": statusBg = UITheme.StatusRepairBg; statusFg = UITheme.StatusRepairFg; break;
                    case "报废": statusBg = UITheme.StatusRetiredBg; statusFg = UITheme.StatusRetiredFg; break;
                    default: statusBg = UITheme.StatusInUseBg; statusFg = UITheme.StatusInUseFg; break;
                }
                Font fChip = new Font("Microsoft YaHei UI", (int)(24 * s), FontStyle.Bold);
                fonts.Add(fChip);
                SizeF chipSize = g.MeasureString(status, fChip);
                int chipW = (int)(chipSize.Width + 48 * s);
                int chipH = (int)(56 * s);
                Rectangle chipRect = new Rectangle(width - m - chipW, (headerH - chipH) / 2, chipW, chipH);
                using (SolidBrush chipBg = new SolidBrush(statusBg))
                {
                    g.FillPath(chipBg, RoundedRectPath(chipRect, (int)(14 * s)));
                }
                using (StringFormat sf = new StringFormat
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center
                })
                {
                    g.DrawString(status, fChip, new SolidBrush(statusFg), chipRect, sf);
                }

                // ===== 二维码区 =====
                int qrX = m;
                int qrY = headerH + (int)(52 * s);
                Rectangle qrBox = new Rectangle(qrX, qrY, qrSize, qrSize);
                using (SolidBrush boxBg = new SolidBrush(Color.White))
                {
                    g.FillPath(boxBg, RoundedRectPath(qrBox, (int)(20 * s)));
                }
                using (Pen borderPen = new Pen(UITheme.BorderLight, 2f * s))
                {
                    g.DrawPath(borderPen, RoundedRectPath(qrBox, (int)(20 * s)));
                }
                if (qrBitmap != null)
                {
                    int pad = (int)(24 * s);
                    g.DrawImage(qrBitmap, new Rectangle(qrX + pad, qrY + pad, qrSize - pad * 2, qrSize - pad * 2));
                }

                Font fQrCaption = new Font("Microsoft YaHei UI", (int)(22 * s), FontStyle.Regular);
                fonts.Add(fQrCaption);
                using (StringFormat sf = new StringFormat
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center
                })
                {
                    g.DrawString("扫一扫 · 快速查验资产信息", fQrCaption,
                        new SolidBrush(UITheme.TextMuted),
                        new RectangleF(qrX, qrY + qrSize + (int)(8 * s), qrSize, (int)(32 * s)), sf);
                }

                // ===== 资产信息 =====
                Font fSwLabel = new Font("Microsoft YaHei UI", (int)(24 * s), FontStyle.Regular);
                Font fSwValue = new Font("Microsoft YaHei UI", (int)(54 * s), FontStyle.Bold);
                Font fFieldLabel = new Font("Microsoft YaHei UI", (int)(22 * s), FontStyle.Regular);
                Font fFieldValue = new Font("Microsoft YaHei UI", (int)(30 * s), FontStyle.Bold);
                fonts.Add(fSwLabel);
                fonts.Add(fSwValue);
                fonts.Add(fFieldLabel);
                fonts.Add(fFieldValue);

                using (SolidBrush mutedBrush = new SolidBrush(UITheme.TextMuted))
                using (SolidBrush darkBrush = new SolidBrush(UITheme.TextMain))
                {
                    // 资产编号（醒目大字）
                    g.DrawString("资产编号", fSwLabel, mutedBrush, rightX, (int)(208 * s));
                    g.DrawString(swNo, fSwValue, darkBrush, rightX, (int)(242 * s));

                    // 信息网格：2 列 × 3 行
                    int col2X = rightX + (int)(340 * s);
                    int startY = (int)(344 * s);
                    int[] rows = { startY, startY + rowH, startY + rowH * 2 };
                    (string label, string value)[] col1 =
                    {
                        ("设备型号", deviceModel),
                        ("序 列 号", sn),
                        ("责 任 人", owner),
                    };
                    (string label, string value)[] col2 =
                    {
                        ("电 脑 名", hostName),
                        ("部    门", dept),
                        ("厂    区", site),
                    };

                    for (int i = 0; i < 3; i++)
                    {
                        DrawField(g, fFieldLabel, fFieldValue, mutedBrush, darkBrush, col1[i].label, col1[i].value, rightX, rows[i], (int)(300 * s), s);
                        DrawField(g, fFieldLabel, fFieldValue, mutedBrush, darkBrush, col2[i].label, col2[i].value, col2X, rows[i], (int)(300 * s), s);
                    }
                }

                // ===== 底部信息 =====
                using (Pen linePen = new Pen(UITheme.BorderLight, 3f * s))
                {
                    g.DrawLine(linePen, m, (int)(height * s), width - m, (int)(height * s));
                }
                Font fFooter = new Font("Microsoft YaHei UI", (int)(22 * s), FontStyle.Regular);
                fonts.Add(fFooter);
                using (StringFormat sf = new StringFormat
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center
                })
                {
                    g.DrawString(
                        $"IT资产管理系统 · 资产编号 {swNo} · 请勿撕毁标签 · {DateTime.Now:yyyy-MM-dd}",
                        fFooter, new SolidBrush(UITheme.TextMuted),
                        new RectangleF(m, (int)(height * s) + (int)(12 * s), width - m * 2, (int)(40 * s)), sf);
                }

                foreach (Font font in fonts)
                {
                    font.Dispose();
                }
            }

            qrBitmap?.Dispose();
            generatedLabelBitmap = canvas;
            picLabelPreview.Image = generatedLabelBitmap;
            picLabelPreview.SizeMode = PictureBoxSizeMode.Zoom;
        }

        /// <summary>
        /// 绘制“标签名 + 值”字段行（值超宽自动换行）
        /// </summary>
        private static void DrawField(Graphics g, Font labelFont, Font valueFont,
            SolidBrush mutedBrush, SolidBrush darkBrush, string label, string value,
            int x, int y, int width, float scale)
        {
            g.DrawString(label, labelFont, mutedBrush, x, y);
            g.DrawString(value, valueFont, darkBrush, new RectangleF(x, y + (int)(34 * scale), width, (int)(72 * scale)),
                new StringFormat { Trimming = StringTrimming.EllipsisCharacter });
        }

        /// <summary>
        /// 生成圆角矩形路径
        /// </summary>
        private static GraphicsPath RoundedRectPath(Rectangle rect, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int d = radius * 2;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        // 🌟 2. 导出/保存为 PNG 图片
        private void btnSaveImage_Click(object sender, EventArgs e)
        {
            if (generatedLabelBitmap == null) return;

            SaveFileDialog sfd = new SaveFileDialog();
            sfd.Filter = "PNG 图片 (*.png)|*.png";
            sfd.FileName = $"资产标签_{swNo}.png";
            DialogHelper.PrepareSave(sfd);

            if (sfd.ShowDialog() == DialogResult.OK)
            {
                DialogHelper.Remember(sfd);
                generatedLabelBitmap.Save(sfd.FileName, System.Drawing.Imaging.ImageFormat.Png);
                MessageBox.Show("资产标签图片保存成功！", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        // 🌟 3. 一键复制标签图片到系统剪贴板
        private void btnCopy_Click(object sender, EventArgs e)
        {
            if (generatedLabelBitmap == null) return;

            Clipboard.SetImage(generatedLabelBitmap);
            MessageBox.Show("标签图片已成功复制到剪贴板！\n你可以直接在微信/钉钉/Word 中按 Ctrl + V 粘贴。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // 🌟 4.【新增】一键复制二维码编码内容（可发给他人在微信/APP 里扫描）
        private void btnCopyText_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(qrContent)) return;

            Clipboard.SetText(qrContent);
            MessageBox.Show("二维码内容已复制到剪贴板！\n可直接粘贴给他人，用微信扫码即可识别。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // 🌟 5. 调用选择打印机对话框，直接发送至指定标签打印机
        private void btnPrint_Click(object sender, EventArgs e)
        {
            if (generatedLabelBitmap == null) return;
            Bitmap label = generatedLabelBitmap;

            PrintDocument pd = new PrintDocument();
            pd.OriginAtMargins = false;

            // 绘制页面打印事件
            pd.PrintPage += (s, ev) =>
            {
                // 自动适应纸张边界大小并居中打印
                Rectangle bounds = ev.MarginBounds;
                float scale = Math.Min((float)bounds.Width / label.Width, (float)bounds.Height / label.Height);
                int printWidth = (int)(label.Width * scale);
                int printHeight = (int)(label.Height * scale);

                int x = bounds.Left + (bounds.Width - printWidth) / 2;
                int y = bounds.Top + (bounds.Height - printHeight) / 2;

                ev.Graphics!.DrawImage(label, x, y, printWidth, printHeight);
            };

            // 弹出打印机选择框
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

        // 🌟 6. 打印预览
        private void btnPreview_Click(object sender, EventArgs e)
        {
            if (generatedLabelBitmap == null) return;
            Bitmap label = generatedLabelBitmap;

            PrintDocument pd = new PrintDocument();
            pd.PrintPage += (s, ev) =>
            {
                Rectangle bounds = ev.MarginBounds;
                float scale = Math.Min((float)bounds.Width / label.Width, (float)bounds.Height / label.Height);
                int printWidth = (int)(label.Width * scale);
                int printHeight = (int)(label.Height * scale);
                int x = bounds.Left + (bounds.Width - printWidth) / 2;
                int y = bounds.Top + (bounds.Height - printHeight) / 2;
                ev.Graphics!.DrawImage(label, x, y, printWidth, printHeight);
            };

            PrintPreviewDialog previewDialog = new PrintPreviewDialog();
            previewDialog.Document = pd;
            previewDialog.ShowDialog();
        }
    }
}