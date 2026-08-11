using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Windows.Forms;

namespace ITAssetManager
{
    /// <summary>
    /// 高端极简风（Slate & Indigo）UI 主题渲染引擎
    /// 设计理念：去线条化、高柔和对比度、微交互感、高透气留白
    /// </summary>
    public static class UITheme
    {
        // 🎨 1. Tailwind Slate 精致配色色彩库
        public static readonly Color SurfaceBackground = Color.FromArgb(248, 250, 252); // Slate-50 主背景
        public static readonly Color CardBackground = Color.White;                       // 纯白卡片背景

        public static readonly Color Primary = Color.FromArgb(79, 70, 229);              // Indigo-600 高级靛蓝
        public static readonly Color PrimaryHover = Color.FromArgb(67, 56, 202);         // Indigo-700 悬停深蓝

        public static readonly Color TextMain = Color.FromArgb(15, 23, 42);             // Slate-900 主标题黑
        public static readonly Color TextMuted = Color.FromArgb(100, 116, 139);          // Slate-500 次要灰字
        public static readonly Color BorderLight = Color.FromArgb(226, 232, 240);       // Slate-200 柔和微边框

        // 表格配色
        public static readonly Color TableHeaderBg = Color.FromArgb(241, 245, 249);     // Slate-100 表头背景
        public static readonly Color TableRowAlt = Color.FromArgb(250, 250, 250);       // 隔行浅灰
        public static readonly Color TableSelectionBg = Color.FromArgb(238, 242, 255);  // Indigo-50 高级浅蓝选中背景
        public static readonly Color TableSelectionFg = Color.FromArgb(67, 56, 202);    // Indigo-700 高亮文字

        // 柔和状态标签色（微色调马卡龙色系，拒绝刺眼色彩）
        public static readonly Color StatusInUseBg = Color.FromArgb(236, 253, 245);    // Emerald-50 浅翡翠
        public static readonly Color StatusInUseFg = Color.FromArgb(4, 120, 87);       // Emerald-700

        public static readonly Color StatusInStockBg = Color.FromArgb(254, 243, 199);  // Amber-100 浅暖黄
        public static readonly Color StatusInStockFg = Color.FromArgb(180, 83, 9);     // Amber-700

        public static readonly Color StatusSpareBg = Color.FromArgb(239, 246, 255);    // Blue-50 浅天蓝
        public static readonly Color StatusSpareFg = Color.FromArgb(29, 78, 216);      // Blue-700

        public static readonly Color StatusRepairBg = Color.FromArgb(255, 237, 213);   // Orange-100 浅暖橙
        public static readonly Color StatusRepairFg = Color.FromArgb(194, 65, 12);     // Orange-700

        public static readonly Color StatusRetiredBg = Color.FromArgb(255, 228, 230);  // Rose-100 浅玫瑰红
        public static readonly Color StatusRetiredFg = Color.FromArgb(190, 18, 60);    // Rose-700

        /// <summary>
        /// 应用程序全局主题应用
        /// </summary>
        public static void ApplyTheme(Form form)
        {
            if (form == null) return;

            form.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular);
            form.BackColor = SurfaceBackground;

            ApplyThemeToControls(form.Controls);
        }

        private static void ApplyThemeToControls(Control.ControlCollection controls)
        {
            foreach (Control ctrl in controls)
            {
                if (ctrl is DataGridView dgv)
                {
                    StyleDataGridView(dgv);
                }
                else if (ctrl is Button btn)
                {
                    StyleButton(btn);
                }
                else if (ctrl is TextBox || ctrl is ComboBox || ctrl is DateTimePicker)
                {
                    ctrl.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular);
                    ctrl.BackColor = CardBackground;
                }
                else if (ctrl is Label lbl)
                {
                    NormalizeFont(lbl);
                    // 仅对默认文字颜色的标签统一上色；Designer 里特意设置的颜色（如统计卡片）保持原样
                    if (lbl.ForeColor == SystemColors.ControlText)
                    {
                        lbl.ForeColor = (lbl.Font.Bold || lbl.Font.Size > 11) ? TextMain : TextMuted;
                    }
                }
                else if (ctrl is CheckBox || ctrl is RadioButton)
                {
                    ctrl.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular);
                    ctrl.ForeColor = TextMain;
                }
                else if (ctrl is Panel pnl && pnl.BackColor == SystemColors.Control)
                {
                    // 仅把默认灰色面板统一为纯白卡片色；带主题色的面板（KPI 卡片等）保持原样
                    pnl.BackColor = CardBackground;
                }
                else if (ctrl is StatusStrip status)
                {
                    StyleStatusStrip(status);
                }
                else if (ctrl is ContextMenuStrip menu)
                {
                    StyleContextMenu(menu);
                }
                else if (ctrl is ToolStrip strip)
                {
                    StyleToolStrip(strip);
                }

                if (ctrl.HasChildren)
                {
                    ApplyThemeToControls(ctrl.Controls);
                }
            }
        }

        /// <summary>
        /// 统一历史遗留字体（宋体等）为微软雅黑，保持所有窗体观感一致
        /// </summary>
        private static void NormalizeFont(Control ctrl)
        {
            string family = ctrl.Font.FontFamily.Name;
            if (family == "宋体" || family == "SimSun" || family == "SimSun-ExtB" ||
                family == "MS Sans Serif" || family == "Microsoft Sans Serif" || family == "Tahoma")
            {
                ctrl.Font = new Font("Microsoft YaHei UI", ctrl.Font.Size, ctrl.Font.Style);
            }
        }

        /// <summary>
        /// 状态栏：白底、浅灰提示文字
        /// </summary>
        private static void StyleStatusStrip(StatusStrip strip)
        {
            strip.BackColor = CardBackground;
            strip.ForeColor = TextMuted;
            strip.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular);
            strip.GripStyle = ToolStripGripStyle.Hidden;
            foreach (ToolStripItem item in strip.Items)
            {
                item.Font = strip.Font;
                item.ForeColor = TextMuted;
            }
        }

        /// <summary>
        /// 右键菜单：白底、深色文字
        /// </summary>
        private static void StyleContextMenu(ContextMenuStrip menu)
        {
            menu.BackColor = CardBackground;
            menu.ForeColor = TextMain;
            menu.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular);
            foreach (ToolStripItem item in menu.Items)
            {
                item.Font = menu.Font;
                if (item is ToolStripMenuItem mi)
                {
                    mi.ForeColor = TextMain;
                }
            }
        }

        /// <summary>
        /// 工具栏：白底、深色文字
        /// </summary>
        private static void StyleToolStrip(ToolStrip strip)
        {
            strip.BackColor = CardBackground;
            strip.ForeColor = TextMain;
            strip.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular);
            strip.GripStyle = ToolStripGripStyle.Hidden;
            foreach (ToolStripItem item in strip.Items)
            {
                item.Font = strip.Font;
                item.ForeColor = TextMain;
            }
        }

        /// <summary>
        /// 为控件设置圆角（用于 KPI 卡片等现代卡片效果）
        /// </summary>
        public static void RoundedCorners(Control ctrl, int radius = 8)
        {
            if (ctrl == null || ctrl.Width <= 0 || ctrl.Height <= 0) return;

            using (GraphicsPath path = new GraphicsPath())
            {
                int d = radius * 2;
                path.AddArc(0, 0, d, d, 180, 90);
                path.AddArc(ctrl.Width - d, 0, d, d, 270, 90);
                path.AddArc(ctrl.Width - d, ctrl.Height - d, d, d, 0, 90);
                path.AddArc(0, ctrl.Height - d, d, d, 90, 90);
                path.CloseFigure();
                ctrl.Region = new Region(path);
            }
        }

        /// <summary>
        /// 为控件绘制渐变背景（用于登录页品牌区等现代卡片效果），开启双缓冲避免闪烁
        /// </summary>
        public static void ApplyGradient(Control ctrl, Color start, Color end, float angle = 90F)
        {
            if (ctrl == null) return;

            Type t = ctrl.GetType();
            System.Reflection.PropertyInfo? pi = t.GetProperty("DoubleBuffered",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            pi?.SetValue(ctrl, true, null);

            ctrl.Paint += (s, e) =>
            {
                using (LinearGradientBrush brush = new LinearGradientBrush(ctrl.ClientRectangle, start, end, angle))
                {
                    e.Graphics.FillRectangle(brush, ctrl.ClientRectangle);
                }
            };
        }

        /// <summary>
        /// 打造现代 Web 级 DataGridView（轻阴影、高间距、柔和选中）
        /// </summary>
        public static void StyleDataGridView(DataGridView dgv)
        {
            if (dgv == null) return;

            // 开启双缓冲防卡顿
            Type dgvType = dgv.GetType();
            PropertyInfo? pi = dgvType.GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic);
            pi?.SetValue(dgv, true, null);

            dgv.BackgroundColor = CardBackground;
            dgv.BorderStyle = BorderStyle.None;
            dgv.RowHeadersVisible = false;

            // 去掉粗糙网格线，改用极细浅横线
            dgv.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            dgv.GridColor = BorderLight;

            // 增大单元格上下间距，透气不压抑
            dgv.RowTemplate.Height = 42;

            // 自定义现代表头
            dgv.EnableHeadersVisualStyles = false;
            dgv.ColumnHeadersHeight = 44;
            dgv.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;

            DataGridViewCellStyle headerStyle = new DataGridViewCellStyle
            {
                BackColor = TableHeaderBg,
                ForeColor = TextMain,
                Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold),
                Alignment = DataGridViewContentAlignment.MiddleLeft,
                Padding = new Padding(12, 0, 0, 0)
            };
            dgv.ColumnHeadersDefaultCellStyle = headerStyle;

            // 单元格与交替行样式
            dgv.AlternatingRowsDefaultCellStyle.BackColor = TableRowAlt;

            DataGridViewCellStyle cellStyle = new DataGridViewCellStyle
            {
                BackColor = CardBackground,
                ForeColor = TextMain,
                Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular),
                Alignment = DataGridViewContentAlignment.MiddleLeft,
                Padding = new Padding(12, 0, 0, 0),
                // 高级选中效果：不再是用生硬蓝底覆盖，而是采用 Soft Tint 浅色高亮
                SelectionBackColor = TableSelectionBg,
                SelectionForeColor = TableSelectionFg
            };
            dgv.DefaultCellStyle = cellStyle;
        }

        /// <summary>
        /// 动态交互按钮美化（包含 Hover 悬停微渐变动画效果）
        /// </summary>
        public static void StyleButton(Button btn)
        {
            if (btn == null) return;

            btn.FlatStyle = FlatStyle.Flat;
            btn.Cursor = Cursors.Hand;
            string text = btn.Text.Trim();

            // 主逻辑按钮：Indigo 优雅亮色
            if (text.Contains("查询") || text.Contains("搜索") || text.Contains("保存") ||
                text.Contains("新增") || text.Contains("登录") || text.Contains("提交") || text.Contains("确认"))
            {
                btn.FlatAppearance.BorderSize = 0;
                btn.BackColor = Primary;
                btn.ForeColor = Color.White;
                btn.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Bold);

                // 绑定鼠标悬停微交互
                btn.MouseEnter += (s, e) => btn.BackColor = PrimaryHover;
                btn.MouseLeave += (s, e) => btn.BackColor = Primary;
            }
            // 危险/删除/报废按钮：Soft Rose 柔红警示
            else if (text.Contains("删除") || text.Contains("报废") || text.Contains("取消"))
            {
                btn.FlatAppearance.BorderColor = Color.FromArgb(254, 205, 211); // Rose-200
                btn.FlatAppearance.BorderSize = 1;
                btn.BackColor = Color.FromArgb(255, 241, 242);                 // Rose-50
                btn.ForeColor = Color.FromArgb(225, 29, 72);                     // Rose-600
                btn.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular);

                btn.MouseEnter += (s, e) => btn.BackColor = Color.FromArgb(254, 226, 226);
                btn.MouseLeave += (s, e) => btn.BackColor = Color.FromArgb(255, 241, 242);
            }
            // 通用辅助按钮：纯白卡片 + 微边框
            else
            {
                btn.FlatAppearance.BorderColor = BorderLight;
                btn.FlatAppearance.BorderSize = 1;
                btn.BackColor = CardBackground;
                btn.ForeColor = TextMain;
                btn.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular);

                btn.MouseEnter += (s, e) => btn.BackColor = TableHeaderBg;
                btn.MouseLeave += (s, e) => btn.BackColor = CardBackground;
            }
        }
    }
}