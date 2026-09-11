This file is a merged representation of a subset of the codebase, containing specifically included files and files not matching ignore patterns, combined into a single document by Repomix.

# File Summary

## Purpose
This file contains a packed representation of a subset of the repository's contents that is considered the most important context.
It is designed to be easily consumable by AI systems for analysis, code review,
or other automated processes.

## File Format
The content is organized as follows:
1. This summary section
2. Repository information
3. Directory structure
4. Repository files (if enabled)
5. Multiple file entries, each consisting of:
  a. A header with the file path (## File: path/to/file)
  b. The full contents of the file in a code block

## Usage Guidelines
- This file should be treated as read-only. Any changes should be made to the
  original repository files, not this packed version.
- When processing this file, use the file path to distinguish
  between different files in the repository.
- Be aware that this file may contain sensitive information. Handle it with
  the same level of security as you would the original repository.

## Notes
- Some files may have been excluded based on .gitignore rules and Repomix's configuration
- Binary files are not included in this packed representation. Please refer to the Repository Structure section for a complete list of file paths, including binary files
- Only files matching these patterns are included: **/*Transfer*, **/*Retire*, **/*WorkOrder*, **/*Log*, **/*Recycle*, **/*Batch*, **/*QrCode*
- Files matching these patterns are excluded: **/bin/**, **/obj/**
- Files matching patterns in .gitignore are excluded
- Files matching default ignore patterns are excluded
- Files are sorted by Git change count (files with more changes are at the bottom)

# Directory Structure
```
ITAssetManager/
  Repositories (数据访问层)/
    WorkOrderRepository.cs
  Utils (工具层)/
    AppLogger.cs
  Views (视图层)/
    FormLogHistory.cs
    FormLogHistory.Designer.cs
    FormLogHistory.resx
    FormLogin.cs
    FormLogin.Designer.cs
    FormLogin.resx
    FormQrCode.cs
    FormQrCode.Designer.cs
    FormQrCode.resx
    FormRecycleBin.cs
    FormRecycleBin.Designer.cs
    FormRecycleBin.resx
    FormTransfer.cs
    FormTransfer.Designer.cs
    FormTransfer.resx
    FormWorkOrder.cs
    FormWorkOrder.Designer.cs
    FormWorkOrder.resx
ITAssetManager.Wpf/
  BatchAssetWindow.xaml
  BatchAssetWindow.xaml.cs
  LogHistoryWindow.xaml
  LogHistoryWindow.xaml.cs
  LoginWindow.xaml
  LoginWindow.xaml.cs
  QrCodeWindow.xaml
  QrCodeWindow.xaml.cs
  RecycleBinWindow.xaml
  RecycleBinWindow.xaml.cs
  TransferWindow.xaml
  TransferWindow.xaml.cs
  WorkOrderWindow.xaml
  WorkOrderWindow.xaml.cs
```

# Files

## File: ITAssetManager/Repositories (数据访问层)/WorkOrderRepository.cs
```csharp
using Microsoft.Data.SqlClient;
using System;
using System.Data;
using System.Threading.Tasks;

namespace ITAssetManager
{
    public class WorkOrderRepository
    {
        /// <summary>
        /// 登记维修工单（事务）：工单入库 + 资产日志写入在同一个事务内完成。
        /// 工单联动：登记【未解决】工单且资产处于 在用/闲置/备用/借出 时，自动置为「维修中」并写入日志；
        /// 报废/维修中资产不重复改动。任一步失败整体回滚，不会出现"工单已建但状态/日志缺失"。
        /// </summary>
        public async Task<bool> AddWorkOrderAsync(
            string swNo, string requester, string category,
            string symptom, bool isResolved, string solution,
            string keywords, string handler)
        {
            string insertSql = @"
                INSERT INTO IT_Troubleshooting_Logs 
                (SW_No, Repair_Date, Requester, Issue_Category, Symptom, Is_Resolved, Solution, Keywords, Handler)
                VALUES 
                (@swNo, GETDATE(), @requester, @category, @symptom, @isResolved, @solution, @keywords, @handler)";

            SqlParameter[] insertParams = new SqlParameter[]
            {
                new SqlParameter("@swNo", string.IsNullOrEmpty(swNo) ? (object)DBNull.Value : swNo),
                new SqlParameter("@requester", requester),
                new SqlParameter("@category", category),
                new SqlParameter("@symptom", symptom),
                new SqlParameter("@isResolved", isResolved ? 1 : 0),
                new SqlParameter("@solution", solution),
                new SqlParameter("@keywords", keywords),
                new SqlParameter("@handler", handler)
            };

            string updateStatusSql = @"
                UPDATE Assets_Master 
                SET STATUS = @inRepair, UpdatedAt = GETDATE()
                WHERE SW_No = @swNo 
                  AND (IsDeleted IS NULL OR IsDeleted = 0)
                  AND STATUS IN (@inUse, @inStock, @spare, @borrowed)";

            SqlParameter[] updateStatusParams = new SqlParameter[]
            {
                new SqlParameter("@swNo", swNo),
                new SqlParameter("@inRepair", AssetStatus.InRepair),
                new SqlParameter("@inUse", AssetStatus.InUse),
                new SqlParameter("@inStock", AssetStatus.InStock),
                new SqlParameter("@spare", AssetStatus.Spare),
                new SqlParameter("@borrowed", AssetStatus.Borrowed)
            };

            try
            {
                int total = await SqlHelper.ExecuteInTransactionAsync(async (conn, tx) =>
                {
                    int count = 0;

                    using (SqlCommand cmd = new SqlCommand(insertSql, conn, tx))
                    {
                        cmd.Parameters.AddRange(insertParams);
                        count += await cmd.ExecuteNonQueryAsync();
                    }

                    // 工单联动：未解决工单 → 在用/闲置/备用/借出 资产自动置「维修中」（报废/维修中不重复改动）
                    int statusChanged = 0;
                    if (!isResolved && !string.IsNullOrEmpty(swNo))
                    {
                        using (SqlCommand cmd = new SqlCommand(updateStatusSql, conn, tx))
                        {
                            cmd.Parameters.AddRange(updateStatusParams);
                            statusChanged = await cmd.ExecuteNonQueryAsync();
                        }
                    }

                    // 资产日志与工单同事务（状态自动变更时在日志中注明）
                    if (!string.IsNullOrEmpty(swNo))
                    {
                        string logText = $"报修人:[{requester}]，现象:[{symptom}]，解决状态:[{(isResolved ? "已解决" : "待跟进")}]"
                            + (statusChanged > 0 ? "，资产状态已自动置为维修中" : "");
                        var (logSql, logParams) = SqlHelper.BuildLogCommand(swNo, "设备维修", logText, handler);
                        using (SqlCommand logCmd = new SqlCommand(logSql, conn, tx))
                        {
                            if (logParams != null && logParams.Length > 0)
                            {
                                logCmd.Parameters.AddRange(logParams);
                            }
                            count += await logCmd.ExecuteNonQueryAsync();
                        }
                    }

                    return count;
                }, IsolationLevel.ReadCommitted);

                return total > 0;
            }
            catch (Exception ex)
            {
                // 事务整体回滚，工单不落库；日志仅输出到控制台，不向上抛原始 SQL 给用户
                Console.WriteLine("维修工单登记失败（事务已回滚）：" + ex.Message);
                return false;
            }
        }

        /// <summary>
        /// 某资产的维修工单历史（按时间倒序，列名带中文别名，供详情页 DataGrid 直接绑定）。
        /// </summary>
        public async Task<DataTable> GetWorkOrdersAsync(string swNo, int limit = 50)
        {
            string sql = @"
                SELECT TOP (@limit)
                    Repair_Date AS '报修时间',
                    Requester AS '报修人',
                    Issue_Category AS '问题分类',
                    Symptom AS '故障现象',
                    CASE WHEN Is_Resolved = 1 THEN N'已解决' ELSE N'待跟进' END AS '解决状态',
                    Solution AS '解决方案',
                    Handler AS '处理人'
                FROM IT_Troubleshooting_Logs
                WHERE SW_No = @swNo
                ORDER BY Repair_Date DESC";

            return await SqlHelper.ExecuteTableAsync(sql,
                new SqlParameter("@swNo", swNo),
                new SqlParameter("@limit", limit));
        }
    }
}
```

## File: ITAssetManager/Utils (工具层)/AppLogger.cs
```csharp
using System;
using System.IO;
using System.Text;

namespace ITAssetManager
{
    /// <summary>
    /// 持久化错误日志（追加写，线程安全）：运行时异常写入 exe 同目录 Logs\error.log。
    /// 背景：多数窗口 catch 只弹 MessageBox（用户可见但不可追溯），部分路径仅 Console.WriteLine
    /// （只有调试可见）——发生问题后无法事后定位。本类统一落盘，供运维/开发排查。
    /// 日志写入失败绝不影响主流程（静默降级）。
    /// </summary>
    public static class AppLogger
    {
        private static readonly object Sync = new();

        /// <summary>日志目录（exe 同目录 Logs，与数据库备份目录约定一致）</summary>
        public static string LogDirectory { get; } = Path.Combine(AppContext.BaseDirectory, "Logs");

        /// <summary>错误日志文件路径</summary>
        public static string LogFilePath { get; } = Path.Combine(LogDirectory, "error.log");

        static AppLogger()
        {
            try { Directory.CreateDirectory(LogDirectory); }
            catch { /* 目录创建失败：写入时再兜底，日志不影响主流程 */ }
        }

        /// <summary>记录异常（含堆栈）</summary>
        public static void Error(string context, Exception ex)
        {
            if (ex == null) return;
            Write($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{context}] {ex.GetType().Name}: {ex.Message}{Environment.NewLine}{ex.StackTrace}{Environment.NewLine}");
        }

        /// <summary>记录纯文本错误信息（无异常对象时用）</summary>
        public static void Error(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            Write($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}");
        }

        /// <summary>
        /// 落盘采集会话日志（每次采集/重采/巡检一份独立文件，按 类型-时间戳 命名）。
        /// 与 error.log 分工：本方法记录采集过程的完整窗口日志（含逐台成败/重试/比对），
        /// error.log 只记异常。返回文件路径；写入失败返回 null（静默降级，不影响主流程）。
        /// </summary>
        public static string? WriteSessionLog(string kind, string content)
        {
            try
            {
                Directory.CreateDirectory(LogDirectory);
                string path = Path.Combine(LogDirectory, $"{kind}-{DateTime.Now:yyyyMMdd_HHmmss}.log");
                File.WriteAllText(path, content ?? string.Empty, new UTF8Encoding(false));
                return path;
            }
            catch
            {
                // 日志落盘失败（磁盘只读/权限不足等）静默降级
                return null;
            }
        }

        private static void Write(string line)
        {
            try
            {
                lock (Sync)
                {
                    File.AppendAllText(LogFilePath, line, new UTF8Encoding(false));
                }
            }
            catch
            {
                // 日志失败不影响主流程（磁盘只读/权限不足等场景静默降级）
            }
        }
    }
}
```

## File: ITAssetManager/Views (视图层)/FormLogHistory.cs
```csharp
using Sunny.UI;
using System;
using System.Data;
using System.Windows.Forms;

namespace ITAssetManager
{
    public partial class FormLogHistory : UIForm
    {
        private string currentSwNo = "";
        private readonly AssetRepository _assetRepository = new AssetRepository();

        // 构造函数：接收 Form1 传过来的资产编号
        public FormLogHistory(string swNo)
        {
            InitializeComponent();
            UITheme.ApplyTheme(this); // 🌟 加在这一行！[cite: 4]

            this.currentSwNo = swNo;
            this.Text = $"资产 [{swNo}] 的历史变更履历";
            this.StartPosition = FormStartPosition.CenterParent; // 居中弹出
        }

        private void FormLogHistory_Load(object sender, EventArgs e)
        {
            LoadLogs();
        }

        private void LoadLogs()
        {
            // 🌟 使用仓储层按时间倒序查出这台设备的所有日志
            DataTable dt = _assetRepository.GetAssetLogs(currentSwNo);

            dgvLogs.DataSource = dt;

            // 自动调整列宽，让变动详情列占满剩余空间
            if (dgvLogs.Columns.Count > 0)
            {
                dgvLogs.Columns["详细变更内容"]!.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            }
        }
    }
}
```

## File: ITAssetManager/Views (视图层)/FormLogHistory.Designer.cs
```csharp
namespace ITAssetManager
{
    partial class FormLogHistory
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            dgvLogs = new DataGridView();
            lblPageTitle = new Label();
            ((System.ComponentModel.ISupportInitialize)dgvLogs).BeginInit();
            SuspendLayout();
            // 
            // lblPageTitle
            // 
            lblPageTitle.Font = new Font("Microsoft YaHei UI", 16F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblPageTitle.ForeColor = Color.FromArgb(15, 23, 42);
            lblPageTitle.Location = new Point(16, 40);
            lblPageTitle.Name = "lblPageTitle";
            lblPageTitle.Size = new Size(400, 32);
            lblPageTitle.TabIndex = 1;
            lblPageTitle.Text = "变更日志";
            lblPageTitle.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // dgvLogs
            // 
            dgvLogs.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            dgvLogs.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dgvLogs.Location = new Point(16, 78);
            dgvLogs.Name = "dgvLogs";
            dgvLogs.Size = new Size(768, 476);
            dgvLogs.TabIndex = 0;
            // 
            // FormLogHistory
            // 
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(800, 570);
            Controls.Add(lblPageTitle);
            Controls.Add(dgvLogs);
            Name = "FormLogHistory";
            Text = "资产变更履历";
            ZoomScaleRect = new Rectangle(15, 15, 800, 570);
            Load += FormLogHistory_Load;
            ((System.ComponentModel.ISupportInitialize)dgvLogs).EndInit();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private DataGridView dgvLogs;
        private Label lblPageTitle;
    }
}
```

## File: ITAssetManager/Views (视图层)/FormLogHistory.resx
```
<?xml version="1.0" encoding="utf-8"?>
<root>
  <!--
    Microsoft ResX Schema

    Version 2.0

    The primary goals of this format is to allow a simple XML format
    that is mostly human readable. The generation and parsing of the
    various data types are done through the TypeConverter classes
    associated with the data types.

    Example:

    ... ado.net/XML headers & schema ...
    <resheader name="resmimetype">text/microsoft-resx</resheader>
    <resheader name="version">2.0</resheader>
    <resheader name="reader">System.Resources.ResXResourceReader, System.Windows.Forms, ...</resheader>
    <resheader name="writer">System.Resources.ResXResourceWriter, System.Windows.Forms, ...</resheader>
    <data name="Name1"><value>this is my long string</value><comment>this is a comment</comment></data>
    <data name="Color1" type="System.Drawing.Color, System.Drawing">Blue</data>
    <data name="Bitmap1" mimetype="application/x-microsoft.net.object.binary.base64">
        <value>[base64 mime encoded serialized .NET Framework object]</value>
    </data>
    <data name="Icon1" type="System.Drawing.Icon, System.Drawing" mimetype="application/x-microsoft.net.object.bytearray.base64">
        <value>[base64 mime encoded string representing a byte array form of the .NET Framework object]</value>
        <comment>This is a comment</comment>
    </data>

    There are any number of "resheader" rows that contain simple
    name/value pairs.

    Each data row contains a name, and value. The row also contains a
    type or mimetype. Type corresponds to a .NET class that support
    text/value conversion through the TypeConverter architecture.
    Classes that don't support this are serialized and stored with the
    mimetype set.

    The mimetype is used for serialized objects, and tells the
    ResXResourceReader how to depersist the object. This is currently not
    extensible. For a given mimetype the value must be set accordingly:

    Note - application/x-microsoft.net.object.binary.base64 is the format
    that the ResXResourceWriter will generate, however the reader can
    read any of the formats listed below.

    mimetype: application/x-microsoft.net.object.binary.base64
    value   : The object must be serialized with
            : System.Runtime.Serialization.Formatters.Binary.BinaryFormatter
            : and then encoded with base64 encoding.

    mimetype: application/x-microsoft.net.object.soap.base64
    value   : The object must be serialized with
            : System.Runtime.Serialization.Formatters.Soap.SoapFormatter
            : and then encoded with base64 encoding.

    mimetype: application/x-microsoft.net.object.bytearray.base64
    value   : The object must be serialized into a byte array
            : using a System.ComponentModel.TypeConverter
            : and then encoded with base64 encoding.
    -->
  <xsd:schema id="root" xmlns="" xmlns:xsd="http://www.w3.org/2001/XMLSchema" xmlns:msdata="urn:schemas-microsoft-com:xml-msdata">
    <xsd:import namespace="http://www.w3.org/XML/1998/namespace" />
    <xsd:element name="root" msdata:IsDataSet="true">
      <xsd:complexType>
        <xsd:choice maxOccurs="unbounded">
          <xsd:element name="metadata">
            <xsd:complexType>
              <xsd:sequence>
                <xsd:element name="value" type="xsd:string" minOccurs="0" />
              </xsd:sequence>
              <xsd:attribute name="name" use="required" type="xsd:string" />
              <xsd:attribute name="type" type="xsd:string" />
              <xsd:attribute name="mimetype" type="xsd:string" />
              <xsd:attribute ref="xml:space" />
            </xsd:complexType>
          </xsd:element>
          <xsd:element name="assembly">
            <xsd:complexType>
              <xsd:attribute name="alias" type="xsd:string" />
              <xsd:attribute name="name" type="xsd:string" />
            </xsd:complexType>
          </xsd:element>
          <xsd:element name="data">
            <xsd:complexType>
              <xsd:sequence>
                <xsd:element name="value" type="xsd:string" minOccurs="0" msdata:Ordinal="1" />
                <xsd:element name="comment" type="xsd:string" minOccurs="0" msdata:Ordinal="2" />
              </xsd:sequence>
              <xsd:attribute name="name" type="xsd:string" use="required" msdata:Ordinal="1" />
              <xsd:attribute name="type" type="xsd:string" msdata:Ordinal="3" />
              <xsd:attribute name="mimetype" type="xsd:string" msdata:Ordinal="4" />
              <xsd:attribute ref="xml:space" />
            </xsd:complexType>
          </xsd:element>
          <xsd:element name="resheader">
            <xsd:complexType>
              <xsd:sequence>
                <xsd:element name="value" type="xsd:string" minOccurs="0" msdata:Ordinal="1" />
              </xsd:sequence>
              <xsd:attribute name="name" type="xsd:string" use="required" />
            </xsd:complexType>
          </xsd:element>
        </xsd:choice>
      </xsd:complexType>
    </xsd:element>
  </xsd:schema>
  <resheader name="resmimetype">
    <value>text/microsoft-resx</value>
  </resheader>
  <resheader name="version">
    <value>2.0</value>
  </resheader>
  <resheader name="reader">
    <value>System.Resources.ResXResourceReader, System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value>
  </resheader>
  <resheader name="writer">
    <value>System.Resources.ResXResourceWriter, System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value>
  </resheader>
</root>
```

## File: ITAssetManager/Views (视图层)/FormLogin.cs
```csharp
using Sunny.UI;
using System;
using System.Data;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ITAssetManager
{
    public partial class FormLogin : UIForm
    {
        private readonly UserRepository _userRepository = new UserRepository();

        public FormLogin()
        {
            InitializeComponent();

            UITheme.ApplyTheme(this); // 🌟 全局统一主题

            // 🌟 品牌区深靛蓝渐变背景
            UITheme.ApplyGradient(pnlBrand, UITheme.Primary, Color.FromArgb(30, 27, 75), 90F);

            // 🌟 登录按钮保持大号主色样式，输入框保持舒适字号
            btnLogin.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold);
            btnCancel.Font = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Regular);
            txtUsername.Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Regular);
            txtPassword.Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Regular);
        }

        private async void btnLogin_Click(object sender, EventArgs e)
        {
            string username = txtUsername.Text.Trim();
            string password = txtPassword.Text.Trim();

            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
            {
                MessageBox.Show("请输入账号和密码！", "提示");
                return;
            }

            btnLogin.Enabled = false;
            btnLogin.Text = "登录中...";

            try
            {
                DataRow? row = await _userRepository.GetUserByCredentialsAsync(username, password);

                if (row != null)
                {
                    CurrentUser.Username = row["Username"].ToString()!;
                    CurrentUser.RealName = row["Real_Name"]?.ToString() ?? username;
                    CurrentUser.Role = row["Role"]?.ToString() ?? "User";

                    this.DialogResult = DialogResult.OK;
                    this.Close();
                }
                else
                {
                    MessageBox.Show("账号或密码错误，请重新输入！", "登录失败");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("登录过程发生错误：" + ex.Message, "系统错误");
            }
            finally
            {
                btnLogin.Enabled = true;
                btnLogin.Text = "登录";
            }
        }

        private void btnCancel_Click(object sender, EventArgs e)
        {
            Application.Exit();
        }
    }
}
```

## File: ITAssetManager/Views (视图层)/FormLogin.Designer.cs
```csharp
namespace ITAssetManager
{
    partial class FormLogin
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            pnlBrand = new Panel();
            lblCopyright = new Label();
            lblTitle = new Label();
            lblLogo = new Label();
            lblWelcome = new Label();
            lblWelcomeSub = new Label();
            lblAccount = new Label();
            txtUsername = new TextBox();
            lblPwd = new Label();
            txtPassword = new TextBox();
            btnLogin = new Button();
            btnCancel = new Button();
            pnlBrand.SuspendLayout();
            SuspendLayout();
            // 
            // pnlBrand
            // 
            pnlBrand.BackColor = Color.FromArgb(79, 70, 229);
            pnlBrand.Controls.Add(lblCopyright);
            pnlBrand.Controls.Add(lblTitle);
            pnlBrand.Controls.Add(lblLogo);
            pnlBrand.Location = new Point(0, 35);
            pnlBrand.Name = "pnlBrand";
            pnlBrand.Size = new Size(520, 600);
            pnlBrand.TabIndex = 0;
            // 
            // lblCopyright
            // 
            lblCopyright.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblCopyright.ForeColor = Color.FromArgb(165, 180, 252);
            lblCopyright.Location = new Point(0, 538);
            lblCopyright.Name = "lblCopyright";
            lblCopyright.Size = new Size(520, 24);
            lblCopyright.TabIndex = 3;
            lblCopyright.Text = "© 2026 BGX IT 资产管理平台";
            lblCopyright.TextAlign = ContentAlignment.MiddleCenter;
            // 
            // lblTitle
            // 
            lblTitle.AutoSize = true;
            lblTitle.Font = new Font("Microsoft YaHei UI", 24F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblTitle.ForeColor = Color.White;
            lblTitle.Location = new Point(110, 280);
            lblTitle.Name = "lblTitle";
            lblTitle.Size = new Size(329, 42);
            lblTitle.TabIndex = 1;
            lblTitle.Text = "BGX IT 资产管理系统";
            // 
            // lblLogo
            // 
            lblLogo.Font = new Font("Microsoft YaHei UI", 32F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblLogo.ForeColor = Color.White;
            lblLogo.Location = new Point(190, 130);
            lblLogo.Name = "lblLogo";
            lblLogo.Size = new Size(140, 110);
            lblLogo.TabIndex = 0;
            lblLogo.Text = "BGX";
            lblLogo.TextAlign = ContentAlignment.MiddleCenter;
            // 
            // lblWelcome
            // 
            lblWelcome.AutoSize = true;
            lblWelcome.Font = new Font("Microsoft YaHei UI", 22F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblWelcome.ForeColor = Color.FromArgb(15, 23, 42);
            lblWelcome.Location = new Point(590, 120);
            lblWelcome.Name = "lblWelcome";
            lblWelcome.Size = new Size(137, 40);
            lblWelcome.TabIndex = 4;
            lblWelcome.Text = "欢迎登录";
            // 
            // lblWelcomeSub
            // 
            lblWelcomeSub.AutoSize = true;
            lblWelcomeSub.Font = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblWelcomeSub.ForeColor = Color.FromArgb(100, 116, 139);
            lblWelcomeSub.Location = new Point(590, 172);
            lblWelcomeSub.Name = "lblWelcomeSub";
            lblWelcomeSub.Size = new Size(275, 20);
            lblWelcomeSub.TabIndex = 5;
            lblWelcomeSub.Text = "请输入账号和密码，开始您的资产管理工作";
            // 
            // lblAccount
            // 
            lblAccount.AutoSize = true;
            lblAccount.Font = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblAccount.ForeColor = Color.FromArgb(15, 23, 42);
            lblAccount.Location = new Point(590, 222);
            lblAccount.Name = "lblAccount";
            lblAccount.Size = new Size(61, 19);
            lblAccount.TabIndex = 6;
            lblAccount.Text = "账号";
            // 
            // txtUsername
            // 
            txtUsername.BorderStyle = BorderStyle.FixedSingle;
            txtUsername.Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Regular, GraphicsUnit.Point, 134);
            txtUsername.Location = new Point(590, 248);
            txtUsername.Name = "txtUsername";
            txtUsername.Size = new Size(340, 38);
            txtUsername.TabIndex = 7;
            // 
            // lblPwd
            // 
            lblPwd.AutoSize = true;
            lblPwd.Font = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblPwd.ForeColor = Color.FromArgb(15, 23, 42);
            lblPwd.Location = new Point(590, 306);
            lblPwd.Name = "lblPwd";
            lblPwd.Size = new Size(61, 19);
            lblPwd.TabIndex = 8;
            lblPwd.Text = "密码";
            // 
            // txtPassword
            // 
            txtPassword.BorderStyle = BorderStyle.FixedSingle;
            txtPassword.Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Regular, GraphicsUnit.Point, 134);
            txtPassword.Location = new Point(590, 332);
            txtPassword.Name = "txtPassword";
            txtPassword.PasswordChar = '*';
            txtPassword.Size = new Size(340, 38);
            txtPassword.TabIndex = 9;
            // 
            // btnLogin
            // 
            btnLogin.BackColor = Color.FromArgb(79, 70, 229);
            btnLogin.FlatStyle = FlatStyle.Flat;
            btnLogin.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 134);
            btnLogin.ForeColor = Color.White;
            btnLogin.Location = new Point(590, 404);
            btnLogin.Name = "btnLogin";
            btnLogin.Size = new Size(340, 44);
            btnLogin.TabIndex = 10;
            btnLogin.Text = "登录";
            btnLogin.UseVisualStyleBackColor = false;
            btnLogin.Click += btnLogin_Click;
            // 
            // btnCancel
            // 
            btnCancel.BackColor = Color.White;
            btnCancel.FlatAppearance.BorderColor = Color.FromArgb(226, 232, 240);
            btnCancel.FlatStyle = FlatStyle.Flat;
            btnCancel.Font = new Font("Microsoft YaHei UI", 10.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            btnCancel.ForeColor = Color.FromArgb(15, 23, 42);
            btnCancel.Location = new Point(590, 462);
            btnCancel.Name = "btnCancel";
            btnCancel.Size = new Size(340, 42);
            btnCancel.TabIndex = 11;
            btnCancel.Text = "取 消";
            btnCancel.UseVisualStyleBackColor = false;
            btnCancel.Click += btnCancel_Click;
            // 
            // FormLogin
            // 
            AcceptButton = btnLogin;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Color.FromArgb(248, 250, 252);
            CancelButton = btnCancel;
            ClientSize = new Size(960, 600);
            Controls.Add(btnCancel);
            Controls.Add(btnLogin);
            Controls.Add(txtPassword);
            Controls.Add(lblPwd);
            Controls.Add(txtUsername);
            Controls.Add(lblAccount);
            Controls.Add(lblWelcomeSub);
            Controls.Add(lblWelcome);
            Controls.Add(pnlBrand);
            MaximizeBox = false;
            MinimizeBox = false;
            Name = "FormLogin";
            Text = "BGX IT 资产管理系统 - 系统登录";
            ZoomScaleRect = new Rectangle(15, 15, 960, 600);
            pnlBrand.ResumeLayout(false);
            pnlBrand.PerformLayout();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private Panel pnlBrand;
        private Label lblLogo;
        private Label lblTitle;
        private Label lblCopyright;
        private Label lblWelcome;
        private Label lblWelcomeSub;
        private Label lblAccount;
        private TextBox txtUsername;
        private Label lblPwd;
        private TextBox txtPassword;
        private Button btnLogin;
        private Button btnCancel;
    }
}
```

## File: ITAssetManager/Views (视图层)/FormLogin.resx
```
<?xml version="1.0" encoding="utf-8"?>
<root>
  <!--
    Microsoft ResX Schema

    Version 2.0

    The primary goals of this format is to allow a simple XML format
    that is mostly human readable. The generation and parsing of the
    various data types are done through the TypeConverter classes
    associated with the data types.

    Example:

    ... ado.net/XML headers & schema ...
    <resheader name="resmimetype">text/microsoft-resx</resheader>
    <resheader name="version">2.0</resheader>
    <resheader name="reader">System.Resources.ResXResourceReader, System.Windows.Forms, ...</resheader>
    <resheader name="writer">System.Resources.ResXResourceWriter, System.Windows.Forms, ...</resheader>
    <data name="Name1"><value>this is my long string</value><comment>this is a comment</comment></data>
    <data name="Color1" type="System.Drawing.Color, System.Drawing">Blue</data>
    <data name="Bitmap1" mimetype="application/x-microsoft.net.object.binary.base64">
        <value>[base64 mime encoded serialized .NET Framework object]</value>
    </data>
    <data name="Icon1" type="System.Drawing.Icon, System.Drawing" mimetype="application/x-microsoft.net.object.bytearray.base64">
        <value>[base64 mime encoded string representing a byte array form of the .NET Framework object]</value>
        <comment>This is a comment</comment>
    </data>

    There are any number of "resheader" rows that contain simple
    name/value pairs.

    Each data row contains a name, and value. The row also contains a
    type or mimetype. Type corresponds to a .NET class that support
    text/value conversion through the TypeConverter architecture.
    Classes that don't support this are serialized and stored with the
    mimetype set.

    The mimetype is used for serialized objects, and tells the
    ResXResourceReader how to depersist the object. This is currently not
    extensible. For a given mimetype the value must be set accordingly:

    Note - application/x-microsoft.net.object.binary.base64 is the format
    that the ResXResourceWriter will generate, however the reader can
    read any of the formats listed below.

    mimetype: application/x-microsoft.net.object.binary.base64
    value   : The object must be serialized with
            : System.Runtime.Serialization.Formatters.Binary.BinaryFormatter
            : and then encoded with base64 encoding.

    mimetype: application/x-microsoft.net.object.soap.base64
    value   : The object must be serialized with
            : System.Runtime.Serialization.Formatters.Soap.SoapFormatter
            : and then encoded with base64 encoding.

    mimetype: application/x-microsoft.net.object.bytearray.base64
    value   : The object must be serialized into a byte array
            : using a System.ComponentModel.TypeConverter
            : and then encoded with base64 encoding.
    -->
  <xsd:schema id="root" xmlns="" xmlns:xsd="http://www.w3.org/2001/XMLSchema" xmlns:msdata="urn:schemas-microsoft-com:xml-msdata">
    <xsd:import namespace="http://www.w3.org/XML/1998/namespace" />
    <xsd:element name="root" msdata:IsDataSet="true">
      <xsd:complexType>
        <xsd:choice maxOccurs="unbounded">
          <xsd:element name="metadata">
            <xsd:complexType>
              <xsd:sequence>
                <xsd:element name="value" type="xsd:string" minOccurs="0" />
              </xsd:sequence>
              <xsd:attribute name="name" use="required" type="xsd:string" />
              <xsd:attribute name="type" type="xsd:string" />
              <xsd:attribute name="mimetype" type="xsd:string" />
              <xsd:attribute ref="xml:space" />
            </xsd:complexType>
          </xsd:element>
          <xsd:element name="assembly">
            <xsd:complexType>
              <xsd:attribute name="alias" type="xsd:string" />
              <xsd:attribute name="name" type="xsd:string" />
            </xsd:complexType>
          </xsd:element>
          <xsd:element name="data">
            <xsd:complexType>
              <xsd:sequence>
                <xsd:element name="value" type="xsd:string" minOccurs="0" msdata:Ordinal="1" />
                <xsd:element name="comment" type="xsd:string" minOccurs="0" msdata:Ordinal="2" />
              </xsd:sequence>
              <xsd:attribute name="name" type="xsd:string" use="required" msdata:Ordinal="1" />
              <xsd:attribute name="type" type="xsd:string" msdata:Ordinal="3" />
              <xsd:attribute name="mimetype" type="xsd:string" msdata:Ordinal="4" />
              <xsd:attribute ref="xml:space" />
            </xsd:complexType>
          </xsd:element>
          <xsd:element name="resheader">
            <xsd:complexType>
              <xsd:sequence>
                <xsd:element name="value" type="xsd:string" minOccurs="0" msdata:Ordinal="1" />
              </xsd:sequence>
              <xsd:attribute name="name" type="xsd:string" use="required" />
            </xsd:complexType>
          </xsd:element>
        </xsd:choice>
      </xsd:complexType>
    </xsd:element>
  </xsd:schema>
  <resheader name="resmimetype">
    <value>text/microsoft-resx</value>
  </resheader>
  <resheader name="version">
    <value>2.0</value>
  </resheader>
  <resheader name="reader">
    <value>System.Resources.ResXResourceReader, System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value>
  </resheader>
  <resheader name="writer">
    <value>System.Resources.ResXResourceWriter, System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value>
  </resheader>
</root>
```

## File: ITAssetManager/Views (视图层)/FormQrCode.cs
```csharp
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
```

## File: ITAssetManager/Views (视图层)/FormQrCode.Designer.cs
```csharp
namespace ITAssetManager
{
    partial class FormQrCode
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            picLabelPreview = new PictureBox();
            btnSaveImage = new Button();
            btnPrint = new Button();
            btnCopy = new Button();
            btnCopyText = new Button();
            btnPreview = new Button();
            lblPageTitle = new Label();
            lblSize = new Label();
            cmbLabelSize = new ComboBox();
            pnlCard = new Panel();
            ((System.ComponentModel.ISupportInitialize)picLabelPreview).BeginInit();
            pnlCard.SuspendLayout();
            SuspendLayout();
            // 
            // lblPageTitle
            // 
            lblPageTitle.Font = new Font("Microsoft YaHei UI", 16F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblPageTitle.ForeColor = Color.FromArgb(15, 23, 42);
            lblPageTitle.Location = new Point(16, 12);
            lblPageTitle.Name = "lblPageTitle";
            lblPageTitle.Size = new Size(220, 32);
            lblPageTitle.TabIndex = 4;
            lblPageTitle.Text = "资产标签预览";
            lblPageTitle.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // lblSize
            // 
            lblSize.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            lblSize.Font = new Font("Microsoft YaHei UI", 9.5F);
            lblSize.ForeColor = Color.FromArgb(100, 116, 139);
            lblSize.Location = new Point(466, 20);
            lblSize.Name = "lblSize";
            lblSize.Size = new Size(76, 20);
            lblSize.TabIndex = 6;
            lblSize.Text = "标签尺寸:";
            lblSize.TextAlign = ContentAlignment.MiddleRight;
            // 
            // cmbLabelSize
            // 
            cmbLabelSize.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            cmbLabelSize.DropDownStyle = ComboBoxStyle.DropDownList;
            cmbLabelSize.Font = new Font("Microsoft YaHei UI", 9.5F);
            cmbLabelSize.Location = new Point(548, 16);
            cmbLabelSize.Name = "cmbLabelSize";
            cmbLabelSize.Size = new Size(116, 28);
            cmbLabelSize.TabIndex = 7;
            cmbLabelSize.SelectedIndexChanged += cmbLabelSize_SelectedIndexChanged;
            // 
            // pnlCard
            // 
            pnlCard.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            pnlCard.BackColor = Color.White;
            pnlCard.Controls.Add(picLabelPreview);
            pnlCard.Location = new Point(16, 52);
            pnlCard.Name = "pnlCard";
            pnlCard.Size = new Size(648, 376);
            pnlCard.TabIndex = 5;
            // 
            // picLabelPreview
            // 
            picLabelPreview.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            picLabelPreview.Location = new Point(24, 24);
            picLabelPreview.Name = "picLabelPreview";
            picLabelPreview.Size = new Size(600, 328);
            picLabelPreview.TabIndex = 0;
            picLabelPreview.TabStop = false;
            // 
            // btnSaveImage
            // 
            btnSaveImage.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            btnSaveImage.Location = new Point(24, 440);
            btnSaveImage.Name = "btnSaveImage";
            btnSaveImage.Size = new Size(120, 40);
            btnSaveImage.TabIndex = 1;
            btnSaveImage.Text = "保存 PNG";
            btnSaveImage.UseVisualStyleBackColor = true;
            btnSaveImage.Click += btnSaveImage_Click;
            // 
            // btnCopy
            // 
            btnCopy.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            btnCopy.Location = new Point(154, 440);
            btnCopy.Name = "btnCopy";
            btnCopy.Size = new Size(110, 40);
            btnCopy.TabIndex = 3;
            btnCopy.Text = "复制图片";
            btnCopy.UseVisualStyleBackColor = true;
            btnCopy.Click += btnCopy_Click;
            // 
            // btnCopyText
            // 
            btnCopyText.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            btnCopyText.Location = new Point(274, 440);
            btnCopyText.Name = "btnCopyText";
            btnCopyText.Size = new Size(120, 40);
            btnCopyText.TabIndex = 8;
            btnCopyText.Text = "复制二维码";
            btnCopyText.UseVisualStyleBackColor = true;
            btnCopyText.Click += btnCopyText_Click;
            // 
            // btnPrint
            // 
            btnPrint.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            btnPrint.Location = new Point(404, 440);
            btnPrint.Name = "btnPrint";
            btnPrint.Size = new Size(120, 40);
            btnPrint.TabIndex = 2;
            btnPrint.Text = "打印标签";
            btnPrint.UseVisualStyleBackColor = true;
            btnPrint.Click += btnPrint_Click;
            // 
            // btnPreview
            // 
            btnPreview.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            btnPreview.Location = new Point(534, 440);
            btnPreview.Name = "btnPreview";
            btnPreview.Size = new Size(120, 40);
            btnPreview.TabIndex = 9;
            btnPreview.Text = "打印预览";
            btnPreview.UseVisualStyleBackColor = true;
            btnPreview.Click += btnPreview_Click;
            // 
            // FormQrCode
            // 
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(680, 500);
            Controls.Add(cmbLabelSize);
            Controls.Add(lblSize);
            Controls.Add(btnPreview);
            Controls.Add(btnCopyText);
            Controls.Add(btnCopy);
            Controls.Add(btnPrint);
            Controls.Add(btnSaveImage);
            Controls.Add(pnlCard);
            Controls.Add(lblPageTitle);
            Name = "FormQrCode";
            Text = "资产标签预览";
            Load += FormQrCode_Load;
            ((System.ComponentModel.ISupportInitialize)picLabelPreview).EndInit();
            pnlCard.ResumeLayout(false);
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private PictureBox picLabelPreview;
        private Button btnSaveImage;
        private Button btnPrint;
        private Button btnCopy;
        private Button btnCopyText;
        private Button btnPreview;
        private Label lblPageTitle;
        private Label lblSize;
        private ComboBox cmbLabelSize;
        private Panel pnlCard;
    }
}
```

## File: ITAssetManager/Views (视图层)/FormQrCode.resx
```
<?xml version="1.0" encoding="utf-8"?>
<root>
  <!--
    Microsoft ResX Schema

    Version 2.0

    The primary goals of this format is to allow a simple XML format
    that is mostly human readable. The generation and parsing of the
    various data types are done through the TypeConverter classes
    associated with the data types.

    Example:

    ... ado.net/XML headers & schema ...
    <resheader name="resmimetype">text/microsoft-resx</resheader>
    <resheader name="version">2.0</resheader>
    <resheader name="reader">System.Resources.ResXResourceReader, System.Windows.Forms, ...</resheader>
    <resheader name="writer">System.Resources.ResXResourceWriter, System.Windows.Forms, ...</resheader>
    <data name="Name1"><value>this is my long string</value><comment>this is a comment</comment></data>
    <data name="Color1" type="System.Drawing.Color, System.Drawing">Blue</data>
    <data name="Bitmap1" mimetype="application/x-microsoft.net.object.binary.base64">
        <value>[base64 mime encoded serialized .NET Framework object]</value>
    </data>
    <data name="Icon1" type="System.Drawing.Icon, System.Drawing" mimetype="application/x-microsoft.net.object.bytearray.base64">
        <value>[base64 mime encoded string representing a byte array form of the .NET Framework object]</value>
        <comment>This is a comment</comment>
    </data>

    There are any number of "resheader" rows that contain simple
    name/value pairs.

    Each data row contains a name, and value. The row also contains a
    type or mimetype. Type corresponds to a .NET class that support
    text/value conversion through the TypeConverter architecture.
    Classes that don't support this are serialized and stored with the
    mimetype set.

    The mimetype is used for serialized objects, and tells the
    ResXResourceReader how to depersist the object. This is currently not
    extensible. For a given mimetype the value must be set accordingly:

    Note - application/x-microsoft.net.object.binary.base64 is the format
    that the ResXResourceWriter will generate, however the reader can
    read any of the formats listed below.

    mimetype: application/x-microsoft.net.object.binary.base64
    value   : The object must be serialized with
            : System.Runtime.Serialization.Formatters.Binary.BinaryFormatter
            : and then encoded with base64 encoding.

    mimetype: application/x-microsoft.net.object.soap.base64
    value   : The object must be serialized with
            : System.Runtime.Serialization.Formatters.Soap.SoapFormatter
            : and then encoded with base64 encoding.

    mimetype: application/x-microsoft.net.object.bytearray.base64
    value   : The object must be serialized into a byte array
            : using a System.ComponentModel.TypeConverter
            : and then encoded with base64 encoding.
    -->
  <xsd:schema id="root" xmlns="" xmlns:xsd="http://www.w3.org/2001/XMLSchema" xmlns:msdata="urn:schemas-microsoft-com:xml-msdata">
    <xsd:import namespace="http://www.w3.org/XML/1998/namespace" />
    <xsd:element name="root" msdata:IsDataSet="true">
      <xsd:complexType>
        <xsd:choice maxOccurs="unbounded">
          <xsd:element name="metadata">
            <xsd:complexType>
              <xsd:sequence>
                <xsd:element name="value" type="xsd:string" minOccurs="0" />
              </xsd:sequence>
              <xsd:attribute name="name" use="required" type="xsd:string" />
              <xsd:attribute name="type" type="xsd:string" />
              <xsd:attribute name="mimetype" type="xsd:string" />
              <xsd:attribute ref="xml:space" />
            </xsd:complexType>
          </xsd:element>
          <xsd:element name="assembly">
            <xsd:complexType>
              <xsd:attribute name="alias" type="xsd:string" />
              <xsd:attribute name="name" type="xsd:string" />
            </xsd:complexType>
          </xsd:element>
          <xsd:element name="data">
            <xsd:complexType>
              <xsd:sequence>
                <xsd:element name="value" type="xsd:string" minOccurs="0" msdata:Ordinal="1" />
                <xsd:element name="comment" type="xsd:string" minOccurs="0" msdata:Ordinal="2" />
              </xsd:sequence>
              <xsd:attribute name="name" type="xsd:string" use="required" msdata:Ordinal="1" />
              <xsd:attribute name="type" type="xsd:string" msdata:Ordinal="3" />
              <xsd:attribute name="mimetype" type="xsd:string" msdata:Ordinal="4" />
              <xsd:attribute ref="xml:space" />
            </xsd:complexType>
          </xsd:element>
          <xsd:element name="resheader">
            <xsd:complexType>
              <xsd:sequence>
                <xsd:element name="value" type="xsd:string" minOccurs="0" msdata:Ordinal="1" />
              </xsd:sequence>
              <xsd:attribute name="name" type="xsd:string" use="required" />
            </xsd:complexType>
          </xsd:element>
        </xsd:choice>
      </xsd:complexType>
    </xsd:element>
  </xsd:schema>
  <resheader name="resmimetype">
    <value>text/microsoft-resx</value>
  </resheader>
  <resheader name="version">
    <value>2.0</value>
  </resheader>
  <resheader name="reader">
    <value>System.Resources.ResXResourceReader, System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value>
  </resheader>
  <resheader name="writer">
    <value>System.Resources.ResXResourceWriter, System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value>
  </resheader>
</root>
```

## File: ITAssetManager/Views (视图层)/FormRecycleBin.cs
```csharp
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
```

## File: ITAssetManager/Views (视图层)/FormRecycleBin.Designer.cs
```csharp
namespace ITAssetManager
{
    partial class FormRecycleBin
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            dataGridView1 = new DataGridView();
            btnRestore = new Button();
            btnPurge = new Button();
            btnRefresh = new Button();
            btnClose = new Button();
            lblTitle = new Label();
            lblHint = new Label();
            ((System.ComponentModel.ISupportInitialize)dataGridView1).BeginInit();
            SuspendLayout();
            // 
            // dataGridView1
            // 
            dataGridView1.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            dataGridView1.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dataGridView1.Location = new Point(16, 78);
            dataGridView1.Name = "dataGridView1";
            dataGridView1.Size = new Size(728, 340);
            dataGridView1.TabIndex = 0;
            // 
            // btnRestore
            // 
            btnRestore.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            btnRestore.Location = new Point(414, 442);
            btnRestore.Name = "btnRestore";
            btnRestore.Size = new Size(110, 40);
            btnRestore.TabIndex = 3;
            btnRestore.Text = "恢复选中";
            btnRestore.UseVisualStyleBackColor = true;
            btnRestore.Click += btnRestore_Click;
            // 
            // btnPurge
            // 
            btnPurge.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            btnPurge.Location = new Point(534, 442);
            btnPurge.Name = "btnPurge";
            btnPurge.Size = new Size(110, 40);
            btnPurge.TabIndex = 4;
            btnPurge.Text = "彻底删除";
            btnPurge.UseVisualStyleBackColor = true;
            btnPurge.Click += btnPurge_Click;
            // 
            // btnRefresh
            // 
            btnRefresh.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            btnRefresh.Location = new Point(24, 442);
            btnRefresh.Name = "btnRefresh";
            btnRefresh.Size = new Size(100, 40);
            btnRefresh.TabIndex = 2;
            btnRefresh.Text = "刷新";
            btnRefresh.UseVisualStyleBackColor = true;
            btnRefresh.Click += btnRefresh_Click;
            // 
            // btnClose
            // 
            btnClose.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            btnClose.Location = new Point(654, 442);
            btnClose.Name = "btnClose";
            btnClose.Size = new Size(90, 40);
            btnClose.TabIndex = 5;
            btnClose.Text = "关闭";
            btnClose.UseVisualStyleBackColor = true;
            btnClose.Click += btnClose_Click;
            // 
            // lblTitle
            // 
            lblTitle.Font = new Font("Microsoft YaHei UI", 16F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblTitle.ForeColor = Color.FromArgb(15, 23, 42);
            lblTitle.Location = new Point(16, 40);
            lblTitle.Name = "lblTitle";
            lblTitle.Size = new Size(300, 32);
            lblTitle.TabIndex = 1;
            lblTitle.Text = "回收站";
            lblTitle.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // lblHint
            // 
            lblHint.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            lblHint.AutoSize = false;
            lblHint.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblHint.ForeColor = Color.FromArgb(100, 116, 139);
            lblHint.Location = new Point(140, 450);
            lblHint.Name = "lblHint";
            lblHint.Size = new Size(240, 20);
            lblHint.TabIndex = 6;
            lblHint.Text = "已删除设备可在此恢复或彻底删除";
            lblHint.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // FormRecycleBin
            // 
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(760, 496);
            Controls.Add(lblHint);
            Controls.Add(btnClose);
            Controls.Add(btnPurge);
            Controls.Add(btnRestore);
            Controls.Add(btnRefresh);
            Controls.Add(lblTitle);
            Controls.Add(dataGridView1);
            Name = "FormRecycleBin";
            Text = "回收站";
            ZoomScaleRect = new Rectangle(15, 15, 760, 496);
            Load += FormRecycleBin_Load;
            ((System.ComponentModel.ISupportInitialize)dataGridView1).EndInit();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private DataGridView dataGridView1;
        private Button btnRestore;
        private Button btnPurge;
        private Button btnRefresh;
        private Button btnClose;
        private Label lblTitle;
        private Label lblHint;
    }
}
```

## File: ITAssetManager/Views (视图层)/FormRecycleBin.resx
```
<?xml version="1.0" encoding="utf-8"?>
<root>
  <!--
    Microsoft ResX Schema

    Version 2.0

    The primary goals of this format is to allow a simple XML format
    that is mostly human readable. The generation and parsing of the
    various data types are done through the TypeConverter classes
    associated with the data types.

    Example:

    ... ado.net/XML headers & schema ...
    <resheader name="resmimetype">text/microsoft-resx</resheader>
    <resheader name="version">2.0</resheader>
    <resheader name="reader">System.Resources.ResXResourceReader, System.Windows.Forms, ...</resheader>
    <resheader name="writer">System.Resources.ResXResourceWriter, System.Windows.Forms, ...</resheader>
    <data name="Name1"><value>this is my long string</value><comment>this is a comment</comment></data>
    <data name="Color1" type="System.Drawing.Color, System.Drawing">Blue</data>
    <data name="Bitmap1" mimetype="application/x-microsoft.net.object.binary.base64">
        <value>[base64 mime encoded serialized .NET Framework object]</value>
    </data>
    <data name="Icon1" type="System.Drawing.Icon, System.Drawing" mimetype="application/x-microsoft.net.object.bytearray.base64">
        <value>[base64 mime encoded string representing a byte array form of the .NET Framework object]</value>
        <comment>This is a comment</comment>
    </data>

    There are any number of "resheader" rows that contain simple
    name/value pairs.

    Each data row contains a name, and value. The row also contains a
    type or mimetype. Type corresponds to a .NET class that support
    text/value conversion through the TypeConverter architecture.
    Classes that don't support this are serialized and stored with the
    mimetype set.

    The mimetype is used for serialized objects, and tells the
    ResXResourceReader how to depersist the object. This is currently not
    extensible. For a given mimetype the value must be set accordingly:

    Note - application/x-microsoft.net.object.binary.base64 is the format
    that the ResXResourceWriter will generate, however the reader can
    read any of the formats listed below.

    mimetype: application/x-microsoft.net.object.binary.base64
    value   : The object must be serialized with
            : System.Runtime.Serialization.Formatters.Binary.BinaryFormatter
            : and then encoded with base64 encoding.

    mimetype: application/x-microsoft.net.object.soap.base64
    value   : The object must be serialized with
            : System.Runtime.Serialization.Formatters.Soap.SoapFormatter
            : and then encoded with base64 encoding.

    mimetype: application/x-microsoft.net.object.bytearray.base64
    value   : The object must be serialized into a byte array
            : using a System.ComponentModel.TypeConverter
            : and then encoded with base64 encoding.
    -->
  <xsd:schema id="root" xmlns="" xmlns:xsd="http://www.w3.org/2001/XMLSchema" xmlns:msdata="urn:schemas-microsoft-com:xml-msdata">
    <xsd:import namespace="http://www.w3.org/XML/1998/namespace" />
    <xsd:element name="root" msdata:IsDataSet="true">
      <xsd:complexType>
        <xsd:choice maxOccurs="unbounded">
          <xsd:element name="metadata">
            <xsd:complexType>
              <xsd:sequence>
                <xsd:element name="value" type="xsd:string" minOccurs="0" />
              </xsd:sequence>
              <xsd:attribute name="name" use="required" type="xsd:string" />
              <xsd:attribute name="type" type="xsd:string" />
              <xsd:attribute name="mimetype" type="xsd:string" />
              <xsd:attribute ref="xml:space" />
            </xsd:complexType>
          </xsd:element>
          <xsd:element name="assembly">
            <xsd:complexType>
              <xsd:attribute name="alias" type="xsd:string" />
              <xsd:attribute name="name" type="xsd:string" />
            </xsd:complexType>
          </xsd:element>
          <xsd:element name="data">
            <xsd:complexType>
              <xsd:sequence>
                <xsd:element name="value" type="xsd:string" minOccurs="0" msdata:Ordinal="1" />
                <xsd:element name="comment" type="xsd:string" minOccurs="0" msdata:Ordinal="2" />
              </xsd:sequence>
              <xsd:attribute name="name" type="xsd:string" use="required" msdata:Ordinal="1" />
              <xsd:attribute name="type" type="xsd:string" msdata:Ordinal="3" />
              <xsd:attribute name="mimetype" type="xsd:string" msdata:Ordinal="4" />
              <xsd:attribute ref="xml:space" />
            </xsd:complexType>
          </xsd:element>
          <xsd:element name="resheader">
            <xsd:complexType>
              <xsd:sequence>
                <xsd:element name="value" type="xsd:string" minOccurs="0" msdata:Ordinal="1" />
              </xsd:sequence>
              <xsd:attribute name="name" type="xsd:string" use="required" />
            </xsd:complexType>
          </xsd:element>
        </xsd:choice>
      </xsd:complexType>
    </xsd:element>
  </xsd:schema>
  <resheader name="resmimetype">
    <value>text/microsoft-resx</value>
  </resheader>
  <resheader name="version">
    <value>2.0</value>
  </resheader>
  <resheader name="reader">
    <value>System.Resources.ResXResourceReader, System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value>
  </resheader>
  <resheader name="writer">
    <value>System.Resources.ResXResourceWriter, System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value>
  </resheader>
</root>
```

## File: ITAssetManager/Views (视图层)/FormTransfer.cs
```csharp
using Sunny.UI;
using System;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ITAssetManager
{
    public partial class FormTransfer : UIForm
    {
        private string swNo;

        public FormTransfer(string targetSwNo)
        {
            InitializeComponent();
            UITheme.ApplyTheme(this); // 🌟 加在这一行！[cite: 16]
            UITheme.StyleCard(pnlCard); // 白色圆角卡片

            this.swNo = targetSwNo;
            this.Text = $"设备转移办理 - [{swNo}]";
            this.StartPosition = FormStartPosition.CenterParent;
        }

        private async void FormTransfer_Load(object sender, EventArgs e)
        {
            try
            {
                Asset? asset = await _assetRepository.GetAssetBySwNoAsync(swNo);
                if (asset != null)
                {
                    txtSWNo.Text = asset.SwNo;
                    txtHostName.Text = asset.HostName;
                    txtFromOwner.Text = asset.OwnerName;
                    txtFromDept.Text = asset.Department;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("加载资产信息失败：" + ex.Message, "错误");
            }
        }

        // 实例化仓储层对象
        private readonly AssetRepository _assetRepository = new AssetRepository();

        private async void btnSubmit_Click(object sender, EventArgs e)
        {
            string toOwner = txtToOwner.Text.Trim();
            string toDept = cmbToDept.Text.Trim();

            if (string.IsNullOrEmpty(toOwner))
            {
                MessageBox.Show("请输入接收人姓名！", "提示");
                return;
            }

            btnSubmit.Enabled = false;

            try
            {
                bool success = await _assetRepository.TransferAssetAsync(
                    swNo: txtSWNo.Text,
                    hostName: txtHostName.Text,
                    fromOwner: txtFromOwner.Text,
                    fromEmpNo: txtFromEmpNo.Text.Trim(),
                    fromDept: txtFromDept.Text,
                    fromDate: dtpFromDate.Value,
                    toOwner: toOwner,
                    toEmpNo: txtToEmpNo.Text.Trim(),
                    toTitle: txtToTitle.Text.Trim(),
                    toDept: toDept,
                    toDate: dtpToDate.Value,
                    remark: txtRemark.Text.Trim(),
                    operatorName: CurrentUser.RealName ?? "Admin"
                );

                if (success)
                {
                    MessageBox.Show("设备转移办理成功！", "成功");
                    this.DialogResult = DialogResult.OK;
                    this.Close();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("转移办理失败（事务已安全回滚）：" + ex.Message, "系统错误");
            }
            finally
            {
                btnSubmit.Enabled = true;
            }
        }

        private void btnCancel_Click(object sender, EventArgs e)
        {
            this.Close();
        }
    }
}
```

## File: ITAssetManager/Views (视图层)/FormTransfer.Designer.cs
```csharp
namespace ITAssetManager
{
    partial class FormTransfer
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            txtSWNo = new TextBox();
            txtHostName = new TextBox();
            txtFromOwner = new TextBox();
            txtFromEmpNo = new TextBox();
            txtFromDept = new TextBox();
            txtToOwner = new TextBox();
            txtToEmpNo = new TextBox();
            txtToTitle = new TextBox();
            cmbToDept = new TextBox();
            txtRemark = new TextBox();
            btnSubmit = new Button();
            btnCancel = new Button();
            dtpFromDate = new DateTimePicker();
            dtpToDate = new DateTimePicker();
            label1 = new Label();
            label2 = new Label();
            lblPageTitle = new Label();
            pnlCard = new Panel();
            tlpCard = new TableLayoutPanel();
            lblSectionFrom = new Label();
            lblSectionTo = new Label();
            lblSWNo = new Label();
            lblHostName = new Label();
            lblFromOwner = new Label();
            lblFromEmpNo = new Label();
            lblFromDept = new Label();
            lblToOwner = new Label();
            lblToEmpNo = new Label();
            lblToTitle = new Label();
            lblToDept = new Label();
            lblRemark = new Label();
            pnlCard.SuspendLayout();
            tlpCard.SuspendLayout();
            SuspendLayout();
            // 
            // lblPageTitle
            // 
            lblPageTitle.Font = new Font("Microsoft YaHei UI", 16F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblPageTitle.ForeColor = Color.FromArgb(15, 23, 42);
            lblPageTitle.Location = new Point(16, 40);
            lblPageTitle.Name = "lblPageTitle";
            lblPageTitle.Size = new Size(300, 32);
            lblPageTitle.TabIndex = 18;
            lblPageTitle.Text = "设备转移";
            lblPageTitle.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // pnlCard
            // 
            pnlCard.BackColor = Color.White;
            pnlCard.Controls.Add(tlpCard);
            pnlCard.Location = new Point(16, 78);
            pnlCard.Name = "pnlCard";
            pnlCard.Size = new Size(668, 520);
            pnlCard.TabIndex = 19;
            // 
            // tlpCard
            // 
            tlpCard.ColumnCount = 2;
            tlpCard.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            tlpCard.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            tlpCard.Controls.Add(lblSectionFrom, 0, 0);
            tlpCard.Controls.Add(lblSectionTo, 0, 4);
            tlpCard.Dock = DockStyle.Fill;
            tlpCard.Location = new Point(40, 40);
            tlpCard.Margin = new Padding(40, 40, 40, 16);
            tlpCard.Name = "tlpCard";
            tlpCard.RowCount = 9;
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 80F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            tlpCard.Size = new Size(588, 464);
            tlpCard.TabIndex = 32;
            tlpCard.SetColumnSpan(lblSectionFrom, 2);
            tlpCard.SetColumnSpan(lblSectionTo, 2);
            // 
            // lblSectionFrom
            // 
            lblSectionFrom.Dock = DockStyle.Fill;
            lblSectionFrom.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblSectionFrom.ForeColor = Color.FromArgb(15, 23, 42);
            lblSectionFrom.Name = "lblSectionFrom";
            lblSectionFrom.Size = new Size(588, 30);
            lblSectionFrom.TabIndex = 20;
            lblSectionFrom.Text = "转出信息";
            lblSectionFrom.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // lblSectionTo
            // 
            lblSectionTo.Dock = DockStyle.Fill;
            lblSectionTo.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblSectionTo.ForeColor = Color.FromArgb(15, 23, 42);
            lblSectionTo.Name = "lblSectionTo";
            lblSectionTo.Size = new Size(588, 30);
            lblSectionTo.TabIndex = 21;
            lblSectionTo.Text = "接收信息";
            lblSectionTo.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // lblSWNo
            // 
            lblSWNo.AutoSize = false;
            lblSWNo.Dock = DockStyle.Top;
            lblSWNo.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblSWNo.ForeColor = Color.FromArgb(15, 23, 42);
            lblSWNo.Height = 20;
            lblSWNo.Name = "lblSWNo";
            lblSWNo.TabIndex = 22;
            lblSWNo.Text = "资产编号";
            lblSWNo.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtSWNo
            // 
            txtSWNo.Dock = DockStyle.Fill;
            txtSWNo.Name = "txtSWNo";
            txtSWNo.TabIndex = 0;
            // 
            // lblHostName
            // 
            lblHostName.AutoSize = false;
            lblHostName.Dock = DockStyle.Top;
            lblHostName.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblHostName.ForeColor = Color.FromArgb(15, 23, 42);
            lblHostName.Height = 20;
            lblHostName.Name = "lblHostName";
            lblHostName.TabIndex = 23;
            lblHostName.Text = "电脑名";
            lblHostName.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtHostName
            // 
            txtHostName.Dock = DockStyle.Fill;
            txtHostName.Name = "txtHostName";
            txtHostName.TabIndex = 1;
            // 
            // lblFromOwner
            // 
            lblFromOwner.AutoSize = false;
            lblFromOwner.Dock = DockStyle.Top;
            lblFromOwner.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblFromOwner.ForeColor = Color.FromArgb(15, 23, 42);
            lblFromOwner.Height = 20;
            lblFromOwner.Name = "lblFromOwner";
            lblFromOwner.TabIndex = 24;
            lblFromOwner.Text = "转出人姓名";
            lblFromOwner.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtFromOwner
            // 
            txtFromOwner.Dock = DockStyle.Fill;
            txtFromOwner.Name = "txtFromOwner";
            txtFromOwner.TabIndex = 2;
            // 
            // lblFromEmpNo
            // 
            lblFromEmpNo.AutoSize = false;
            lblFromEmpNo.Dock = DockStyle.Top;
            lblFromEmpNo.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblFromEmpNo.ForeColor = Color.FromArgb(15, 23, 42);
            lblFromEmpNo.Height = 20;
            lblFromEmpNo.Name = "lblFromEmpNo";
            lblFromEmpNo.TabIndex = 25;
            lblFromEmpNo.Text = "转出人工号";
            lblFromEmpNo.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtFromEmpNo
            // 
            txtFromEmpNo.Dock = DockStyle.Fill;
            txtFromEmpNo.Name = "txtFromEmpNo";
            txtFromEmpNo.TabIndex = 4;
            // 
            // lblFromDept
            // 
            lblFromDept.AutoSize = false;
            lblFromDept.Dock = DockStyle.Top;
            lblFromDept.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblFromDept.ForeColor = Color.FromArgb(15, 23, 42);
            lblFromDept.Height = 20;
            lblFromDept.Name = "lblFromDept";
            lblFromDept.TabIndex = 26;
            lblFromDept.Text = "转出人部门";
            lblFromDept.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtFromDept
            // 
            txtFromDept.Dock = DockStyle.Fill;
            txtFromDept.Name = "txtFromDept";
            txtFromDept.TabIndex = 5;
            // 
            // label1
            // 
            label1.AutoSize = false;
            label1.Dock = DockStyle.Top;
            label1.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label1.ForeColor = Color.FromArgb(15, 23, 42);
            label1.Height = 20;
            label1.Name = "label1";
            label1.TabIndex = 16;
            label1.Text = "转出日期";
            label1.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // dtpFromDate
            // 
            dtpFromDate.Dock = DockStyle.Fill;
            dtpFromDate.Name = "dtpFromDate";
            dtpFromDate.TabIndex = 14;
            // 
            // lblToOwner
            // 
            lblToOwner.AutoSize = false;
            lblToOwner.Dock = DockStyle.Top;
            lblToOwner.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblToOwner.ForeColor = Color.FromArgb(15, 23, 42);
            lblToOwner.Height = 20;
            lblToOwner.Name = "lblToOwner";
            lblToOwner.TabIndex = 27;
            lblToOwner.Text = "接收人姓名";
            lblToOwner.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtToOwner
            // 
            txtToOwner.Dock = DockStyle.Fill;
            txtToOwner.Name = "txtToOwner";
            txtToOwner.TabIndex = 6;
            // 
            // lblToEmpNo
            // 
            lblToEmpNo.AutoSize = false;
            lblToEmpNo.Dock = DockStyle.Top;
            lblToEmpNo.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblToEmpNo.ForeColor = Color.FromArgb(15, 23, 42);
            lblToEmpNo.Height = 20;
            lblToEmpNo.Name = "lblToEmpNo";
            lblToEmpNo.TabIndex = 28;
            lblToEmpNo.Text = "接收人工号";
            lblToEmpNo.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtToEmpNo
            // 
            txtToEmpNo.Dock = DockStyle.Fill;
            txtToEmpNo.Name = "txtToEmpNo";
            txtToEmpNo.TabIndex = 7;
            // 
            // lblToTitle
            // 
            lblToTitle.AutoSize = false;
            lblToTitle.Dock = DockStyle.Top;
            lblToTitle.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblToTitle.ForeColor = Color.FromArgb(15, 23, 42);
            lblToTitle.Height = 20;
            lblToTitle.Name = "lblToTitle";
            lblToTitle.TabIndex = 29;
            lblToTitle.Text = "职务/职称";
            lblToTitle.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtToTitle
            // 
            txtToTitle.Dock = DockStyle.Fill;
            txtToTitle.Name = "txtToTitle";
            txtToTitle.TabIndex = 8;
            // 
            // lblToDept
            // 
            lblToDept.AutoSize = false;
            lblToDept.Dock = DockStyle.Top;
            lblToDept.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblToDept.ForeColor = Color.FromArgb(15, 23, 42);
            lblToDept.Height = 20;
            lblToDept.Name = "lblToDept";
            lblToDept.TabIndex = 30;
            lblToDept.Text = "接收人部门";
            lblToDept.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // cmbToDept
            // 
            cmbToDept.Dock = DockStyle.Fill;
            cmbToDept.Name = "cmbToDept";
            cmbToDept.TabIndex = 9;
            // 
            // lblRemark
            // 
            lblRemark.AutoSize = false;
            lblRemark.Dock = DockStyle.Top;
            lblRemark.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblRemark.ForeColor = Color.FromArgb(15, 23, 42);
            lblRemark.Height = 20;
            lblRemark.Name = "lblRemark";
            lblRemark.TabIndex = 31;
            lblRemark.Text = "备注";
            lblRemark.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtRemark
            // 
            txtRemark.Dock = DockStyle.Fill;
            txtRemark.Multiline = true;
            txtRemark.Name = "txtRemark";
            txtRemark.TabIndex = 10;
            // 
            // label2
            // 
            label2.AutoSize = false;
            label2.Dock = DockStyle.Top;
            label2.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label2.ForeColor = Color.FromArgb(15, 23, 42);
            label2.Height = 20;
            label2.Name = "label2";
            label2.TabIndex = 17;
            label2.Text = "接收日期";
            label2.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // dtpToDate
            // 
            dtpToDate.Dock = DockStyle.Fill;
            dtpToDate.Name = "dtpToDate";
            dtpToDate.TabIndex = 15;
            // 
            // btnSubmit
            // 
            btnSubmit.Location = new Point(245, 610);
            btnSubmit.Name = "btnSubmit";
            btnSubmit.Size = new Size(100, 40);
            btnSubmit.TabIndex = 12;
            btnSubmit.Text = "确定";
            btnSubmit.UseVisualStyleBackColor = true;
            btnSubmit.Click += btnSubmit_Click;
            // 
            // btnCancel
            // 
            btnCancel.Location = new Point(365, 610);
            btnCancel.Name = "btnCancel";
            btnCancel.Size = new Size(90, 40);
            btnCancel.TabIndex = 13;
            btnCancel.Text = "取消";
            btnCancel.UseVisualStyleBackColor = true;
            btnCancel.Click += btnCancel_Click;
            // 
            // 字段单元格（标签在上、输入在下，加入表格各单元）
            // 
            Panel cell_swNo = new Panel();
            cell_swNo.Dock = DockStyle.Fill;
            cell_swNo.Margin = new Padding(0, 0, 12, 0);
            cell_swNo.Controls.Add(txtSWNo);
            cell_swNo.Controls.Add(lblSWNo);
            tlpCard.Controls.Add(cell_swNo, 0, 1);

            Panel cell_hostName = new Panel();
            cell_hostName.Dock = DockStyle.Fill;
            cell_hostName.Margin = new Padding(0);
            cell_hostName.Controls.Add(txtHostName);
            cell_hostName.Controls.Add(lblHostName);
            tlpCard.Controls.Add(cell_hostName, 1, 1);

            Panel cell_fromOwner = new Panel();
            cell_fromOwner.Dock = DockStyle.Fill;
            cell_fromOwner.Margin = new Padding(0, 0, 12, 0);
            cell_fromOwner.Controls.Add(txtFromOwner);
            cell_fromOwner.Controls.Add(lblFromOwner);
            tlpCard.Controls.Add(cell_fromOwner, 0, 2);

            Panel cell_fromEmpNo = new Panel();
            cell_fromEmpNo.Dock = DockStyle.Fill;
            cell_fromEmpNo.Margin = new Padding(0);
            cell_fromEmpNo.Controls.Add(txtFromEmpNo);
            cell_fromEmpNo.Controls.Add(lblFromEmpNo);
            tlpCard.Controls.Add(cell_fromEmpNo, 1, 2);

            Panel cell_fromDept = new Panel();
            cell_fromDept.Dock = DockStyle.Fill;
            cell_fromDept.Margin = new Padding(0, 0, 12, 0);
            cell_fromDept.Controls.Add(txtFromDept);
            cell_fromDept.Controls.Add(lblFromDept);
            tlpCard.Controls.Add(cell_fromDept, 0, 3);

            Panel cell_fromDate = new Panel();
            cell_fromDate.Dock = DockStyle.Fill;
            cell_fromDate.Margin = new Padding(0);
            cell_fromDate.Controls.Add(dtpFromDate);
            cell_fromDate.Controls.Add(label1);
            tlpCard.Controls.Add(cell_fromDate, 1, 3);

            Panel cell_toOwner = new Panel();
            cell_toOwner.Dock = DockStyle.Fill;
            cell_toOwner.Margin = new Padding(0, 0, 12, 0);
            cell_toOwner.Controls.Add(txtToOwner);
            cell_toOwner.Controls.Add(lblToOwner);
            tlpCard.Controls.Add(cell_toOwner, 0, 5);

            Panel cell_toEmpNo = new Panel();
            cell_toEmpNo.Dock = DockStyle.Fill;
            cell_toEmpNo.Margin = new Padding(0);
            cell_toEmpNo.Controls.Add(txtToEmpNo);
            cell_toEmpNo.Controls.Add(lblToEmpNo);
            tlpCard.Controls.Add(cell_toEmpNo, 1, 5);

            Panel cell_toTitle = new Panel();
            cell_toTitle.Dock = DockStyle.Fill;
            cell_toTitle.Margin = new Padding(0, 0, 12, 0);
            cell_toTitle.Controls.Add(txtToTitle);
            cell_toTitle.Controls.Add(lblToTitle);
            tlpCard.Controls.Add(cell_toTitle, 0, 6);

            Panel cell_toDept = new Panel();
            cell_toDept.Dock = DockStyle.Fill;
            cell_toDept.Margin = new Padding(0);
            cell_toDept.Controls.Add(cmbToDept);
            cell_toDept.Controls.Add(lblToDept);
            tlpCard.Controls.Add(cell_toDept, 1, 6);

            Panel cell_remark = new Panel();
            cell_remark.Dock = DockStyle.Fill;
            cell_remark.Margin = new Padding(0);
            cell_remark.Controls.Add(txtRemark);
            cell_remark.Controls.Add(lblRemark);
            tlpCard.Controls.Add(cell_remark, 0, 7);
            tlpCard.SetColumnSpan(cell_remark, 2);

            Panel cell_toDate = new Panel();
            cell_toDate.Dock = DockStyle.Fill;
            cell_toDate.Margin = new Padding(0);
            cell_toDate.Controls.Add(dtpToDate);
            cell_toDate.Controls.Add(label2);
            tlpCard.Controls.Add(cell_toDate, 0, 8);
            // 
            // FormTransfer
            // 
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(700, 666);
            Controls.Add(btnCancel);
            Controls.Add(btnSubmit);
            Controls.Add(pnlCard);
            Controls.Add(lblPageTitle);
            Name = "FormTransfer";
            Text = "设备转移";
            ZoomScaleRect = new Rectangle(15, 15, 700, 666);
            Load += FormTransfer_Load;
            pnlCard.ResumeLayout(false);
            tlpCard.ResumeLayout(false);
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private System.Windows.Forms.TextBox txtSWNo;
        private System.Windows.Forms.TextBox txtHostName;
        private System.Windows.Forms.TextBox txtFromOwner;
        private System.Windows.Forms.TextBox txtFromEmpNo;
        private System.Windows.Forms.TextBox txtFromDept;
        private System.Windows.Forms.TextBox txtToOwner;
        private System.Windows.Forms.TextBox txtToEmpNo;
        private System.Windows.Forms.TextBox txtToTitle;
        private System.Windows.Forms.TextBox cmbToDept;
        private System.Windows.Forms.TextBox txtRemark;
        private System.Windows.Forms.Button btnSubmit;
        private System.Windows.Forms.Button btnCancel;
        private System.Windows.Forms.DateTimePicker dtpFromDate;
        private System.Windows.Forms.DateTimePicker dtpToDate;
        private Label label1;
        private Label label2;
        private Label lblPageTitle;
        private Panel pnlCard;
        private TableLayoutPanel tlpCard;
        private Label lblSectionFrom;
        private Label lblSectionTo;
        private Label lblSWNo;
        private Label lblHostName;
        private Label lblFromOwner;
        private Label lblFromEmpNo;
        private Label lblFromDept;
        private Label lblToOwner;
        private Label lblToEmpNo;
        private Label lblToTitle;
        private Label lblToDept;
        private Label lblRemark;
    }
}
```

## File: ITAssetManager/Views (视图层)/FormTransfer.resx
```
<?xml version="1.0" encoding="utf-8"?>
<root>
  <!--
    Microsoft ResX Schema

    Version 2.0

    The primary goals of this format is to allow a simple XML format
    that is mostly human readable. The generation and parsing of the
    various data types are done through the TypeConverter classes
    associated with the data types.

    Example:

    ... ado.net/XML headers & schema ...
    <resheader name="resmimetype">text/microsoft-resx</resheader>
    <resheader name="version">2.0</resheader>
    <resheader name="reader">System.Resources.ResXResourceReader, System.Windows.Forms, ...</resheader>
    <resheader name="writer">System.Resources.ResXResourceWriter, System.Windows.Forms, ...</resheader>
    <data name="Name1"><value>this is my long string</value><comment>this is a comment</comment></data>
    <data name="Color1" type="System.Drawing.Color, System.Drawing">Blue</data>
    <data name="Bitmap1" mimetype="application/x-microsoft.net.object.binary.base64">
        <value>[base64 mime encoded serialized .NET Framework object]</value>
    </data>
    <data name="Icon1" type="System.Drawing.Icon, System.Drawing" mimetype="application/x-microsoft.net.object.bytearray.base64">
        <value>[base64 mime encoded string representing a byte array form of the .NET Framework object]</value>
        <comment>This is a comment</comment>
    </data>

    There are any number of "resheader" rows that contain simple
    name/value pairs.

    Each data row contains a name, and value. The row also contains a
    type or mimetype. Type corresponds to a .NET class that support
    text/value conversion through the TypeConverter architecture.
    Classes that don't support this are serialized and stored with the
    mimetype set.

    The mimetype is used for serialized objects, and tells the
    ResXResourceReader how to depersist the object. This is currently not
    extensible. For a given mimetype the value must be set accordingly:

    Note - application/x-microsoft.net.object.binary.base64 is the format
    that the ResXResourceWriter will generate, however the reader can
    read any of the formats listed below.

    mimetype: application/x-microsoft.net.object.binary.base64
    value   : The object must be serialized with
            : System.Runtime.Serialization.Formatters.Binary.BinaryFormatter
            : and then encoded with base64 encoding.

    mimetype: application/x-microsoft.net.object.soap.base64
    value   : The object must be serialized with
            : System.Runtime.Serialization.Formatters.Soap.SoapFormatter
            : and then encoded with base64 encoding.

    mimetype: application/x-microsoft.net.object.bytearray.base64
    value   : The object must be serialized into a byte array
            : using a System.ComponentModel.TypeConverter
            : and then encoded with base64 encoding.
    -->
  <xsd:schema id="root" xmlns="" xmlns:xsd="http://www.w3.org/2001/XMLSchema" xmlns:msdata="urn:schemas-microsoft-com:xml-msdata">
    <xsd:import namespace="http://www.w3.org/XML/1998/namespace" />
    <xsd:element name="root" msdata:IsDataSet="true">
      <xsd:complexType>
        <xsd:choice maxOccurs="unbounded">
          <xsd:element name="metadata">
            <xsd:complexType>
              <xsd:sequence>
                <xsd:element name="value" type="xsd:string" minOccurs="0" />
              </xsd:sequence>
              <xsd:attribute name="name" use="required" type="xsd:string" />
              <xsd:attribute name="type" type="xsd:string" />
              <xsd:attribute name="mimetype" type="xsd:string" />
              <xsd:attribute ref="xml:space" />
            </xsd:complexType>
          </xsd:element>
          <xsd:element name="assembly">
            <xsd:complexType>
              <xsd:attribute name="alias" type="xsd:string" />
              <xsd:attribute name="name" type="xsd:string" />
            </xsd:complexType>
          </xsd:element>
          <xsd:element name="data">
            <xsd:complexType>
              <xsd:sequence>
                <xsd:element name="value" type="xsd:string" minOccurs="0" msdata:Ordinal="1" />
                <xsd:element name="comment" type="xsd:string" minOccurs="0" msdata:Ordinal="2" />
              </xsd:sequence>
              <xsd:attribute name="name" type="xsd:string" use="required" msdata:Ordinal="1" />
              <xsd:attribute name="type" type="xsd:string" msdata:Ordinal="3" />
              <xsd:attribute name="mimetype" type="xsd:string" msdata:Ordinal="4" />
              <xsd:attribute ref="xml:space" />
            </xsd:complexType>
          </xsd:element>
          <xsd:element name="resheader">
            <xsd:complexType>
              <xsd:sequence>
                <xsd:element name="value" type="xsd:string" minOccurs="0" msdata:Ordinal="1" />
              </xsd:sequence>
              <xsd:attribute name="name" type="xsd:string" use="required" />
            </xsd:complexType>
          </xsd:element>
        </xsd:choice>
      </xsd:complexType>
    </xsd:element>
  </xsd:schema>
  <resheader name="resmimetype">
    <value>text/microsoft-resx</value>
  </resheader>
  <resheader name="version">
    <value>2.0</value>
  </resheader>
  <resheader name="reader">
    <value>System.Resources.ResXResourceReader, System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value>
  </resheader>
  <resheader name="writer">
    <value>System.Resources.ResXResourceWriter, System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value>
  </resheader>
</root>
```

## File: ITAssetManager/Views (视图层)/FormWorkOrder.cs
```csharp
using Microsoft.Data.SqlClient;
using Sunny.UI;
using System;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ITAssetManager
{
    public partial class FormWorkOrder : UIForm
    {
        private string defaultSwNo;

        public FormWorkOrder(string swNo = "")
        {
            InitializeComponent();
            UITheme.ApplyTheme(this); // 🌟 加在这一行！[cite: 11]
            UITheme.StyleCard(pnlCard); // 白色圆角卡片

            this.defaultSwNo = swNo;
            this.Text = "IT 维修工单登记";
            this.StartPosition = FormStartPosition.CenterParent;
        }

        private void FormWorkOrder_Load(object sender, EventArgs e)
        {
            if (!string.IsNullOrEmpty(defaultSwNo))
            {
                txtSWNo.Text = defaultSwNo;
            }

            if (cmbCategory.Items.Count == 0)
            {
                cmbCategory.Items.AddRange(new string[] { "软件报错", "硬件故障", "网络连接", "系统蓝屏", "打印机/外设", "账号权限", "其他" });
                cmbCategory.SelectedIndex = 0;
            }
        }

        private readonly WorkOrderRepository _workOrderRepository = new WorkOrderRepository();

        private async void btnSave_Click(object sender, EventArgs e)
        {
            string requester = txtRequester.Text.Trim();
            string symptom = txtSymptom.Text.Trim();

            if (string.IsNullOrEmpty(requester) || string.IsNullOrEmpty(symptom))
            {
                MessageBox.Show("【报修人】和【故障现象】为必填项！", "提示");
                return;
            }

            btnSave.Enabled = false;

            try
            {
                bool success = await _workOrderRepository.AddWorkOrderAsync(
                    swNo: txtSWNo.Text.Trim(),
                    requester: requester,
                    category: cmbCategory.Text,
                    symptom: symptom,
                    isResolved: chkIsResolved.Checked,
                    solution: txtSolution.Text.Trim(),
                    keywords: txtKeywords.Text.Trim(),
                    handler: CurrentUser.RealName ?? "IT运维"
                );

                if (success)
                {
                    MessageBox.Show("维修工单录入成功！知识库已更新。", "成功");
                    this.DialogResult = DialogResult.OK;
                    this.Close();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("工单保存失败：" + ex.Message, "错误");
            }
            finally
            {
                btnSave.Enabled = true;
            }
        }
    }
}
```

## File: ITAssetManager/Views (视图层)/FormWorkOrder.Designer.cs
```csharp
namespace ITAssetManager
{
    partial class FormWorkOrder
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            txtSWNo = new TextBox();
            txtRequester = new TextBox();
            cmbCategory = new ComboBox();
            chkIsResolved = new CheckBox();
            txtSymptom = new TextBox();
            txtSolution = new TextBox();
            txtKeywords = new TextBox();
            btnSave = new Button();
            label1 = new Label();
            label2 = new Label();
            label3 = new Label();
            label4 = new Label();
            label5 = new Label();
            lblPageTitle = new Label();
            pnlCard = new Panel();
            tlpCard = new TableLayoutPanel();
            lblSectionAsset = new Label();
            lblKeywords = new Label();
            pnlCard.SuspendLayout();
            tlpCard.SuspendLayout();
            SuspendLayout();
            // 
            // lblPageTitle
            // 
            lblPageTitle.Font = new Font("Microsoft YaHei UI", 16F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblPageTitle.ForeColor = Color.FromArgb(15, 23, 42);
            lblPageTitle.Location = new Point(16, 40);
            lblPageTitle.Name = "lblPageTitle";
            lblPageTitle.Size = new Size(300, 32);
            lblPageTitle.TabIndex = 13;
            lblPageTitle.Text = "维修工单";
            lblPageTitle.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // pnlCard
            // 
            pnlCard.BackColor = Color.White;
            pnlCard.Controls.Add(tlpCard);
            pnlCard.Location = new Point(16, 78);
            pnlCard.Name = "pnlCard";
            pnlCard.Size = new Size(728, 460);
            pnlCard.TabIndex = 14;
            // 
            // tlpCard
            // 
            tlpCard.ColumnCount = 3;
            tlpCard.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
            tlpCard.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
            tlpCard.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
            tlpCard.Controls.Add(lblSectionAsset, 0, 0);
            tlpCard.Controls.Add(chkIsResolved, 1, 2);
            tlpCard.Controls.Add(txtSymptom, 0, 4);
            tlpCard.Controls.Add(txtSolution, 0, 6);
            tlpCard.Controls.Add(label4, 0, 3);
            tlpCard.Controls.Add(label5, 0, 5);
            tlpCard.Dock = DockStyle.Fill;
            tlpCard.Location = new Point(40, 40);
            tlpCard.Margin = new Padding(40, 40, 40, 20);
            tlpCard.Name = "tlpCard";
            tlpCard.RowCount = 7;
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 80F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
            tlpCard.RowStyles.Add(new RowStyle(SizeType.Absolute, 80F));
            tlpCard.Size = new Size(648, 400);
            tlpCard.TabIndex = 17;
            tlpCard.SetColumnSpan(lblSectionAsset, 3);
            tlpCard.SetColumnSpan(txtSymptom, 3);
            tlpCard.SetColumnSpan(txtSolution, 3);
            tlpCard.SetColumnSpan(label4, 3);
            tlpCard.SetColumnSpan(label5, 3);
            // 
            // lblSectionAsset
            // 
            lblSectionAsset.Dock = DockStyle.Fill;
            lblSectionAsset.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 134);
            lblSectionAsset.ForeColor = Color.FromArgb(15, 23, 42);
            lblSectionAsset.Name = "lblSectionAsset";
            lblSectionAsset.Size = new Size(648, 30);
            lblSectionAsset.TabIndex = 15;
            lblSectionAsset.Text = "资产信息";
            lblSectionAsset.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // label1
            // 
            label1.AutoSize = false;
            label1.Dock = DockStyle.Top;
            label1.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label1.ForeColor = Color.FromArgb(15, 23, 42);
            label1.Height = 20;
            label1.Name = "label1";
            label1.TabIndex = 8;
            label1.Text = "资产编号";
            label1.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtSWNo
            // 
            txtSWNo.Dock = DockStyle.Fill;
            txtSWNo.Name = "txtSWNo";
            txtSWNo.TabIndex = 0;
            // 
            // label2
            // 
            label2.AutoSize = false;
            label2.Dock = DockStyle.Top;
            label2.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label2.ForeColor = Color.FromArgb(15, 23, 42);
            label2.Height = 20;
            label2.Name = "label2";
            label2.TabIndex = 9;
            label2.Text = "报修人";
            label2.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtRequester
            // 
            txtRequester.Dock = DockStyle.Fill;
            txtRequester.Name = "txtRequester";
            txtRequester.TabIndex = 1;
            // 
            // label3
            // 
            label3.AutoSize = false;
            label3.Dock = DockStyle.Top;
            label3.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            label3.ForeColor = Color.FromArgb(15, 23, 42);
            label3.Height = 20;
            label3.Name = "label3";
            label3.TabIndex = 10;
            label3.Text = "故障分类";
            label3.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // cmbCategory
            // 
            cmbCategory.Dock = DockStyle.Fill;
            cmbCategory.FormattingEnabled = true;
            cmbCategory.Name = "cmbCategory";
            cmbCategory.TabIndex = 2;
            // 
            // lblKeywords
            // 
            lblKeywords.AutoSize = false;
            lblKeywords.Dock = DockStyle.Top;
            lblKeywords.Font = new Font("Microsoft YaHei UI", 9.5F, FontStyle.Regular, GraphicsUnit.Point, 134);
            lblKeywords.ForeColor = Color.FromArgb(15, 23, 42);
            lblKeywords.Height = 20;
            lblKeywords.Name = "lblKeywords";
            lblKeywords.TabIndex = 16;
            lblKeywords.Text = "关键词";
            lblKeywords.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtKeywords
            // 
            txtKeywords.Dock = DockStyle.Fill;
            txtKeywords.Name = "txtKeywords";
            txtKeywords.TabIndex = 6;
            // 
            // chkIsResolved
            // 
            chkIsResolved.Anchor = AnchorStyles.Left;
            chkIsResolved.AutoSize = true;
            chkIsResolved.Location = new Point(3, 14);
            chkIsResolved.Name = "chkIsResolved";
            chkIsResolved.Size = new Size(106, 20);
            chkIsResolved.TabIndex = 3;
            chkIsResolved.Text = "已成功解决";
            chkIsResolved.UseVisualStyleBackColor = true;
            // 
            // label4
            // 
            label4.Dock = DockStyle.Fill;
            label4.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 134);
            label4.ForeColor = Color.FromArgb(15, 23, 42);
            label4.Name = "label4";
            label4.Size = new Size(648, 30);
            label4.TabIndex = 11;
            label4.Text = "故障现象";
            label4.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtSymptom
            // 
            txtSymptom.Dock = DockStyle.Fill;
            txtSymptom.Multiline = true;
            txtSymptom.Name = "txtSymptom";
            txtSymptom.TabIndex = 4;
            // 
            // label5
            // 
            label5.Dock = DockStyle.Fill;
            label5.Font = new Font("Microsoft YaHei UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 134);
            label5.ForeColor = Color.FromArgb(15, 23, 42);
            label5.Name = "label5";
            label5.Size = new Size(648, 30);
            label5.TabIndex = 12;
            label5.Text = "解决方案";
            label5.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // txtSolution
            // 
            txtSolution.Dock = DockStyle.Fill;
            txtSolution.Multiline = true;
            txtSolution.Name = "txtSolution";
            txtSolution.TabIndex = 5;
            // 
            // btnSave
            // 
            btnSave.Location = new Point(330, 562);
            btnSave.Name = "btnSave";
            btnSave.Size = new Size(100, 40);
            btnSave.TabIndex = 7;
            btnSave.Text = "保存工单";
            btnSave.UseVisualStyleBackColor = true;
            btnSave.Click += btnSave_Click;
            // 
            // 字段单元格（标签在上、输入在下，加入表格各单元）
            // 
            Panel cell_swNo = new Panel();
            cell_swNo.Dock = DockStyle.Fill;
            cell_swNo.Margin = new Padding(0, 0, 12, 0);
            cell_swNo.Controls.Add(txtSWNo);
            cell_swNo.Controls.Add(label1);
            tlpCard.Controls.Add(cell_swNo, 0, 1);

            Panel cell_requester = new Panel();
            cell_requester.Dock = DockStyle.Fill;
            cell_requester.Margin = new Padding(0, 0, 12, 0);
            cell_requester.Controls.Add(txtRequester);
            cell_requester.Controls.Add(label2);
            tlpCard.Controls.Add(cell_requester, 1, 1);

            Panel cell_category = new Panel();
            cell_category.Dock = DockStyle.Fill;
            cell_category.Margin = new Padding(0);
            cell_category.Controls.Add(cmbCategory);
            cell_category.Controls.Add(label3);
            tlpCard.Controls.Add(cell_category, 2, 1);

            Panel cell_keywords = new Panel();
            cell_keywords.Dock = DockStyle.Fill;
            cell_keywords.Margin = new Padding(0, 0, 12, 0);
            cell_keywords.Controls.Add(txtKeywords);
            cell_keywords.Controls.Add(lblKeywords);
            tlpCard.Controls.Add(cell_keywords, 0, 2);
            // 
            // FormWorkOrder
            // 
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(760, 626);
            Controls.Add(btnSave);
            Controls.Add(pnlCard);
            Controls.Add(lblPageTitle);
            Name = "FormWorkOrder";
            Text = "维修工单";
            ZoomScaleRect = new Rectangle(15, 15, 760, 626);
            Load += FormWorkOrder_Load;
            pnlCard.ResumeLayout(false);
            tlpCard.ResumeLayout(false);
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private TextBox txtSWNo;
        private TextBox txtRequester;
        private ComboBox cmbCategory;
        private CheckBox chkIsResolved;
        private TextBox txtSymptom;
        private TextBox txtSolution;
        private TextBox txtKeywords;
        private Button btnSave;
        private Label label1;
        private Label label2;
        private Label label3;
        private Label label4;
        private Label label5;
        private Label lblPageTitle;
        private Panel pnlCard;
        private TableLayoutPanel tlpCard;
        private Label lblSectionAsset;
        private Label lblKeywords;
    }
}
```

## File: ITAssetManager/Views (视图层)/FormWorkOrder.resx
```
<?xml version="1.0" encoding="utf-8"?>
<root>
  <!--
    Microsoft ResX Schema

    Version 2.0

    The primary goals of this format is to allow a simple XML format
    that is mostly human readable. The generation and parsing of the
    various data types are done through the TypeConverter classes
    associated with the data types.

    Example:

    ... ado.net/XML headers & schema ...
    <resheader name="resmimetype">text/microsoft-resx</resheader>
    <resheader name="version">2.0</resheader>
    <resheader name="reader">System.Resources.ResXResourceReader, System.Windows.Forms, ...</resheader>
    <resheader name="writer">System.Resources.ResXResourceWriter, System.Windows.Forms, ...</resheader>
    <data name="Name1"><value>this is my long string</value><comment>this is a comment</comment></data>
    <data name="Color1" type="System.Drawing.Color, System.Drawing">Blue</data>
    <data name="Bitmap1" mimetype="application/x-microsoft.net.object.binary.base64">
        <value>[base64 mime encoded serialized .NET Framework object]</value>
    </data>
    <data name="Icon1" type="System.Drawing.Icon, System.Drawing" mimetype="application/x-microsoft.net.object.bytearray.base64">
        <value>[base64 mime encoded string representing a byte array form of the .NET Framework object]</value>
        <comment>This is a comment</comment>
    </data>

    There are any number of "resheader" rows that contain simple
    name/value pairs.

    Each data row contains a name, and value. The row also contains a
    type or mimetype. Type corresponds to a .NET class that support
    text/value conversion through the TypeConverter architecture.
    Classes that don't support this are serialized and stored with the
    mimetype set.

    The mimetype is used for serialized objects, and tells the
    ResXResourceReader how to depersist the object. This is currently not
    extensible. For a given mimetype the value must be set accordingly:

    Note - application/x-microsoft.net.object.binary.base64 is the format
    that the ResXResourceWriter will generate, however the reader can
    read any of the formats listed below.

    mimetype: application/x-microsoft.net.object.binary.base64
    value   : The object must be serialized with
            : System.Runtime.Serialization.Formatters.Binary.BinaryFormatter
            : and then encoded with base64 encoding.

    mimetype: application/x-microsoft.net.object.soap.base64
    value   : The object must be serialized with
            : System.Runtime.Serialization.Formatters.Soap.SoapFormatter
            : and then encoded with base64 encoding.

    mimetype: application/x-microsoft.net.object.bytearray.base64
    value   : The object must be serialized into a byte array
            : using a System.ComponentModel.TypeConverter
            : and then encoded with base64 encoding.
    -->
  <xsd:schema id="root" xmlns="" xmlns:xsd="http://www.w3.org/2001/XMLSchema" xmlns:msdata="urn:schemas-microsoft-com:xml-msdata">
    <xsd:import namespace="http://www.w3.org/XML/1998/namespace" />
    <xsd:element name="root" msdata:IsDataSet="true">
      <xsd:complexType>
        <xsd:choice maxOccurs="unbounded">
          <xsd:element name="metadata">
            <xsd:complexType>
              <xsd:sequence>
                <xsd:element name="value" type="xsd:string" minOccurs="0" />
              </xsd:sequence>
              <xsd:attribute name="name" use="required" type="xsd:string" />
              <xsd:attribute name="type" type="xsd:string" />
              <xsd:attribute name="mimetype" type="xsd:string" />
              <xsd:attribute ref="xml:space" />
            </xsd:complexType>
          </xsd:element>
          <xsd:element name="assembly">
            <xsd:complexType>
              <xsd:attribute name="alias" type="xsd:string" />
              <xsd:attribute name="name" type="xsd:string" />
            </xsd:complexType>
          </xsd:element>
          <xsd:element name="data">
            <xsd:complexType>
              <xsd:sequence>
                <xsd:element name="value" type="xsd:string" minOccurs="0" msdata:Ordinal="1" />
                <xsd:element name="comment" type="xsd:string" minOccurs="0" msdata:Ordinal="2" />
              </xsd:sequence>
              <xsd:attribute name="name" type="xsd:string" use="required" msdata:Ordinal="1" />
              <xsd:attribute name="type" type="xsd:string" msdata:Ordinal="3" />
              <xsd:attribute name="mimetype" type="xsd:string" msdata:Ordinal="4" />
              <xsd:attribute ref="xml:space" />
            </xsd:complexType>
          </xsd:element>
          <xsd:element name="resheader">
            <xsd:complexType>
              <xsd:sequence>
                <xsd:element name="value" type="xsd:string" minOccurs="0" msdata:Ordinal="1" />
              </xsd:sequence>
              <xsd:attribute name="name" type="xsd:string" use="required" />
            </xsd:complexType>
          </xsd:element>
        </xsd:choice>
      </xsd:complexType>
    </xsd:element>
  </xsd:schema>
  <resheader name="resmimetype">
    <value>text/microsoft-resx</value>
  </resheader>
  <resheader name="version">
    <value>2.0</value>
  </resheader>
  <resheader name="reader">
    <value>System.Resources.ResXResourceReader, System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value>
  </resheader>
  <resheader name="writer">
    <value>System.Resources.ResXResourceWriter, System.Windows.Forms, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089</value>
  </resheader>
</root>
```

## File: ITAssetManager.Wpf/BatchAssetWindow.xaml
```
<Window x:Class="ITAssetManager.Wpf.BatchAssetWindow"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        xmlns:utils="clr-namespace:ITAssetManager.Wpf.Utils"
        Title="批量操作" Width="460" SizeToContent="Height"
        WindowStartupLocation="CenterOwner" ResizeMode="NoResize"
        FocusManager.FocusedElement="{Binding ElementName=txtToOwner}"
        Background="{StaticResource WindowBgBrush}">
    <StackPanel Margin="24,18,24,18">
        <TextBlock x:Name="lblTitle" Text="批量修改状态" FontSize="{StaticResource FontSizeTitle}" FontWeight="Bold"
                   Foreground="{StaticResource TextBrush}" Margin="0,0,0,6" />
        <TextBlock x:Name="lblCount" Text="" FontSize="{StaticResource FontSizeSmall}"
                   Foreground="{StaticResource MutedTextBrush}" Margin="0,0,0,12" />

        <!-- 状态模式 -->
        <StackPanel x:Name="pnlStatus" Margin="0,0,0,8">
            <TextBlock Text="目标状态" Style="{StaticResource FieldLabel}" />
            <ComboBox x:Name="cmbStatus" Style="{StaticResource FieldCombo}" />
            <TextBlock Text="已报废设备将被自动跳过，不影响其余设备。"
                       Foreground="{StaticResource MutedTextBrush}" FontSize="{StaticResource FontSizeSmall}" Margin="0,6,0,0" />
        </StackPanel>

        <!-- 转移模式 -->
        <StackPanel x:Name="pnlTransfer" Margin="0,0,0,8">
            <TextBlock Text="接收责任人 *" Style="{StaticResource FieldLabel}" />
            <TextBox x:Name="txtToOwner" Style="{StaticResource FieldInput}" />
            <Grid Margin="0,10,0,0">
                <Grid.ColumnDefinitions>
                    <ColumnDefinition Width="*" />
                    <ColumnDefinition Width="12" />
                    <ColumnDefinition Width="*" />
                </Grid.ColumnDefinitions>
                <StackPanel Grid.Column="0">
                    <TextBlock Text="接收部门" Style="{StaticResource FieldLabel}" />
                    <ComboBox x:Name="cmbToDept" Style="{StaticResource FieldCombo}" IsEditable="True" utils:ComboBehavior.OpenOnClick="True" />
                </StackPanel>
                <StackPanel Grid.Column="2">
                    <TextBlock Text="转移日期" Style="{StaticResource FieldLabel}" />
                    <DatePicker x:Name="dpToDate" Height="32" FontSize="{StaticResource FontSizeBody}" />
                </StackPanel>
            </Grid>
        </StackPanel>

        <!-- 受影响资产预览 -->
        <Border Background="{StaticResource CardBrush}" BorderBrush="{StaticResource BorderBrush}"
                BorderThickness="1" CornerRadius="8" Padding="10,8" Margin="0,6,0,0">
            <StackPanel>
                <TextBlock Text="受影响资产" FontSize="{StaticResource FontSizeSmall}" FontWeight="SemiBold"
                           Foreground="{StaticResource TextBrush}" Margin="0,0,0,6" />
                <TextBox x:Name="txtPreview" IsReadOnly="True" TextWrapping="Wrap" Height="88"
                         VerticalScrollBarVisibility="Auto" Background="{StaticResource InputBgBrush}"
                         BorderThickness="0" Padding="4" FontSize="{StaticResource FontSizeSmall}" />
            </StackPanel>
        </Border>

        <StackPanel Orientation="Horizontal" HorizontalAlignment="Right" Margin="0,16,0,0">
            <Button x:Name="btnCancel" Content="取消" Width="90" Height="36" Margin="0,0,10,0"
                    Style="{StaticResource SecondaryButton}" IsCancel="True" />
            <Button x:Name="btnOk" Content="确认" Width="110" Height="36" IsDefault="True"
                    Style="{StaticResource PrimaryButton}" Click="BtnOk_Click" />
        </StackPanel>
    </StackPanel>
</Window>
```

## File: ITAssetManager.Wpf/BatchAssetWindow.xaml.cs
```csharp
using System;
using System.Data;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using ITAssetManager;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 批量操作窗口：对多台选中的资产统一执行「改状态」或「转移」。
    /// 状态模式改 STATUS；转移模式统一变更责任人/部门并写转移日志，均逐台写履历（事务内）。
    /// </summary>
    public partial class BatchAssetWindow : Window
    {
        public enum BatchMode { Status, Transfer }

        private readonly BatchMode _mode;
        private readonly string[] _swNos;
        private readonly AssetRepository _assetRepository = new();

        public BatchAssetWindow(BatchMode mode, string[] swNos)
        {
            InitializeComponent();
            _mode = mode;
            _swNos = swNos;

            pnlTransfer.Visibility = mode == BatchMode.Transfer ? Visibility.Visible : Visibility.Collapsed;
            pnlStatus.Visibility = mode == BatchMode.Status ? Visibility.Visible : Visibility.Collapsed;

            if (mode == BatchMode.Status)
            {
                Title = "批量修改状态";
                lblTitle.Text = "批量修改状态";
                cmbStatus.ItemsSource = new[] { AssetStatus.InUse, AssetStatus.InStock, AssetStatus.Spare, AssetStatus.InRepair, AssetStatus.Borrowed, AssetStatus.Retired };
                cmbStatus.SelectedIndex = 0;
            }
            else
            {
                Title = "批量转移";
                lblTitle.Text = "批量转移";
                dpToDate.SelectedDate = DateTime.Today;
            }

            lblCount.Text = $"将对 {_swNos.Length} 台设备执行本次操作：";
            txtPreview.Text = string.Join("、", _swNos.Take(30)) + (_swNos.Length > 30 ? $" 等共 {_swNos.Length} 台" : "");

            Loaded += async (_, _) =>
            {
                if (mode == BatchMode.Transfer)
                {
                    try
                    {
                        DataTable dt = await _assetRepository.GetDistinctOptionsAsync("Department");
                        cmbToDept.ItemsSource = dt.Rows.Cast<DataRow>()
                            .Select(r => r[0]?.ToString() ?? "").Where(s => !string.IsNullOrWhiteSpace(s)).ToList();
                    }
                    catch { /* 部门选项加载失败不阻断 */ }
                    txtToOwner.Focus();
                }
                else
                {
                    cmbStatus.Focus();
                }
            };
        }

        private async void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_mode == BatchMode.Status)
                {
                    string newStatus = cmbStatus.SelectedItem?.ToString() ?? "";
                    if (string.IsNullOrEmpty(newStatus))
                    {
                        MessageBox.Show("请选择目标状态。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                        return;
                    }
                    await _assetRepository.BatchUpdateStatusAsync(_swNos, newStatus, CurrentUser.RealName ?? "IT管理员");
                }
                else
                {
                    string owner = txtToOwner.Text.Trim();
                    string dept = cmbToDept.Text.Trim();
                    if (string.IsNullOrEmpty(owner))
                    {
                        MessageBox.Show("请填写接收责任人。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                        return;
                    }
                    DateTime date = dpToDate.SelectedDate ?? DateTime.Today;
                    await _assetRepository.BatchTransferAsync(_swNos, owner, dept, date, CurrentUser.RealName ?? "IT管理员");
                }

                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("批量操作失败：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
```

## File: ITAssetManager.Wpf/LogHistoryWindow.xaml
```
<Window x:Class="ITAssetManager.Wpf.LogHistoryWindow"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="变更履历" Width="900" Height="560"
        WindowStartupLocation="CenterOwner" Loaded="Window_Loaded" Background="{StaticResource WindowBgBrush}">
    <Grid Margin="16">
        <Grid.RowDefinitions>
            <RowDefinition Height="Auto" />
            <RowDefinition Height="*" />
            <RowDefinition Height="Auto" />
        </Grid.RowDefinitions>
        <TextBlock x:Name="lblTitle" Text="资产变更履历" FontSize="{StaticResource FontSizeTitle}" FontWeight="Bold"
                   Foreground="{StaticResource TextBrush}" Margin="0,0,0,12" />
        <Border Grid.Row="1" Background="{StaticResource CardBrush}" BorderBrush="{StaticResource BorderBrush}"
                BorderThickness="1" CornerRadius="14">
            <Grid>
                <DataGrid x:Name="dgvLogs" AutoGenerateColumns="False" IsReadOnly="True"
                      HeadersVisibility="Column" GridLinesVisibility="Horizontal"
                      HorizontalGridLinesBrush="{StaticResource GridLineBrush}"
                      BorderThickness="0" Background="{StaticResource CardBrush}"
                      CanUserSortColumns="True" EnableRowVirtualization="True">
                <DataGrid.Columns>
                    <DataGridTextColumn Header="操作时间" Binding="{Binding 操作时间, StringFormat=yyyy-MM-dd HH:mm:ss}" Width="160" />
                    <DataGridTextColumn Header="操作类型" Binding="{Binding 操作类型}" Width="110" />
                    <DataGridTextColumn Header="操作人" Binding="{Binding 操作人}" Width="100" />
                    <DataGridTextColumn Header="详细变更内容" Binding="{Binding 详细变更内容}" Width="*" MaxWidth="420" />
                </DataGrid.Columns>
            </DataGrid>
            <TextBlock Style="{StaticResource EmptyHint}" Text="暂无变更记录"
                       Visibility="{Binding Items.Count, ElementName=dgvLogs, Converter={StaticResource CountToVis}}" />
            </Grid>
        </Border>

        <!-- 分页栏：已加载计数 + 加载更多 -->
        <Grid Grid.Row="2" Margin="0,10,0,0">
            <TextBlock x:Name="lblLogCount" Text="已加载 0 条" VerticalAlignment="Center"
                       Foreground="{StaticResource MutedTextBrush}" FontSize="{StaticResource FontSizeSmall}" />
            <Button x:Name="btnLoadMore" HorizontalAlignment="Right" Padding="10,6"
                    Style="{StaticResource SecondaryButton}" Click="BtnLoadMore_Click" Content="加载更多履历" />
        </Grid>
    </Grid>
</Window>
```

## File: ITAssetManager.Wpf/LogHistoryWindow.xaml.cs
```csharp
using System.Data;
using System.Windows;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 资产变更履历：按时间倒序显示某设备的所有操作日志，分页加载（每页 50 条 + 加载更多），
    /// 避免履历较多的设备一次性全量查询。
    /// </summary>
    public partial class LogHistoryWindow : Window
    {
        private const int PageSize = 50;

        private readonly AssetRepository _assetRepository = new();
        private readonly string _swNo;

        /// <summary>已加载的履历表（跨页追加行，DataView 自动刷新）</summary>
        private readonly DataTable _table = new();

        private int _offset;
        private bool _bound;

        public LogHistoryWindow(string swNo)
        {
            InitializeComponent();
            GridLayoutStore.Register(this);
            _swNo = swNo;
            Title = $"资产 [{swNo}] 的历史变更履历";
            lblTitle.Text = $"资产 [{swNo}] 的历史变更履历";
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            await LoadPageAsync(reset: true);
        }

        private async void BtnLoadMore_Click(object sender, RoutedEventArgs e)
        {
            await LoadPageAsync(reset: false);
        }

        /// <summary>
        /// 分页拉取履历：一次取 PageSize + 1 条，多出的 1 条用于判断是否还有下一页。
        /// 首页绑定 ItemsSource，后续页只追加行（同一 DataTable → DataView 自动更新）。
        /// </summary>
        private async Task LoadPageAsync(bool reset)
        {
            if (reset)
            {
                _offset = 0;
                _table.Clear();
            }

            // 加载期间禁用按钮，防止重复点击触发并发查询；结束后按是否有下一页重新启用
            btnLoadMore.IsEnabled = false;
            try
            {
                // 与主界面抽屉履历同口径，SQL 集中在 AssetRepository
                DataTable dt = await _assetRepository.GetAssetLogsPageAsync(_swNo, _offset, PageSize + 1);

                // 首次加载：克隆列结构作为绑定表，并挂到 DataGrid
                if (!_bound)
                {
                    if (_table.Columns.Count == 0 && dt.Columns.Count > 0)
                    {
                        foreach (DataColumn col in dt.Columns) _table.Columns.Add(col.ColumnName, col.DataType);
                    }
                    dgvLogs.ItemsSource = _table.DefaultView;
                    _bound = true;
                }

                int added = 0;
                foreach (DataRow row in dt.Rows)
                {
                    if (added == PageSize) break; // 第 51 条只用于探测“还有更多”
                    _table.ImportRow(row);
                    added++;
                }

                _offset += added;
                bool hasMore = dt.Rows.Count > PageSize;
                lblLogCount.Text = $"已加载 {_offset} 条" + (hasMore ? "（点击按钮加载更多）" : "（全部）");
                btnLoadMore.Visibility = hasMore ? Visibility.Visible : Visibility.Collapsed;
                btnLoadMore.IsEnabled = hasMore;
            }
            catch (Exception ex)
            {
                MessageBox.Show("加载履历失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
                btnLoadMore.Visibility = Visibility.Collapsed;
            }
        }
    }
}
```

## File: ITAssetManager.Wpf/LoginWindow.xaml
```
<Window x:Class="ITAssetManager.Wpf.LoginWindow"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="IT 资产管理系统 - 登录"
        Width="420" Height="560"
        WindowStartupLocation="CenterScreen"
        ResizeMode="NoResize"
        FocusManager.FocusedElement="{Binding ElementName=txtUsername}"
        Background="{StaticResource BrushWindowBg}">
    <Grid>
        <Grid.RowDefinitions>
            <RowDefinition Height="*" />
            <RowDefinition Height="Auto" />
            <RowDefinition Height="Auto" />
        </Grid.RowDefinitions>

        <!-- 品牌区 -->
        <StackPanel Grid.Row="0" Margin="40,24,40,0" VerticalAlignment="Center">
            <!-- Logo 徽章 -->
            <Border Width="76" Height="76" CornerRadius="26" HorizontalAlignment="Center"
                    Background="{StaticResource BrushPrimaryDim}"
                    BorderBrush="{StaticResource BrushBorderStrong}" BorderThickness="1">
                <Path Data="{StaticResource IconBox}" Width="38" Height="38" Stretch="Uniform"
                      HorizontalAlignment="Center" VerticalAlignment="Center"
                      Stroke="{StaticResource BrushPrimary}" StrokeThickness="2"
                      StrokeStartLineCap="Round" StrokeEndLineCap="Round" StrokeLineJoin="Round" />
            </Border>
            <TextBlock Text="IT 资产管理系统" FontSize="22" FontWeight="Bold" HorizontalAlignment="Center"
                       Foreground="{StaticResource BrushTextHigh}" Margin="0,18,0,0" />
            <TextBlock Text="BGX IT Asset Manager" FontSize="{StaticResource FontSizeBody}"
                       Foreground="{StaticResource BrushPrimary}" HorizontalAlignment="Center" Margin="0,6,0,0" />
            <TextBlock Text="轻松管理 · 清爽体验" FontSize="{StaticResource FontSizeTiny}"
                       Foreground="{StaticResource BrushTextLow}" HorizontalAlignment="Center" Margin="0,4,0,0" />
        </StackPanel>

        <!-- 登录卡片 -->
        <Border Grid.Row="1" Margin="36,0,36,12" Padding="28,24"
                Background="{StaticResource CardBrush}"
                BorderBrush="{StaticResource BorderBrush}" BorderThickness="1"
                CornerRadius="16">
            <StackPanel>
                <TextBlock Text="账号" Foreground="{StaticResource MutedTextBrush}"
                           FontSize="{StaticResource FontSizeSmall}" />
                <TextBox x:Name="txtUsername" Height="38" Margin="0,6,0,16" FontSize="{StaticResource FontSizeMedium}"
                         Padding="10,4" VerticalContentAlignment="Center"
                         BorderBrush="{StaticResource BorderBrush}" BorderThickness="1" />

                <TextBlock Text="密码" Foreground="{StaticResource MutedTextBrush}"
                           FontSize="{StaticResource FontSizeSmall}" />
                <PasswordBox x:Name="txtPassword" Height="38" Margin="0,6,0,22" FontSize="{StaticResource FontSizeMedium}"
                             Padding="10,4" VerticalContentAlignment="Center"
                             BorderBrush="{StaticResource BorderBrush}" BorderThickness="1"
                             KeyDown="TxtPassword_KeyDown" />

                <Button x:Name="btnLogin" Style="{StaticResource PrimaryButton}" IsDefault="True"
                        Height="44" FontSize="{StaticResource FontSizeSubtitle}" FontWeight="Bold"
                        Click="BtnLogin_Click">
                    <TextBlock x:Name="txtLoginLabel" Text="登录"
                               FontSize="{StaticResource FontSizeSubtitle}" FontWeight="Bold" />
                </Button>
            </StackPanel>
        </Border>

        <!-- 脚注：系统归属与求助提示（低对比弱化，不干扰登录主流程） -->
        <TextBlock Grid.Row="2" HorizontalAlignment="Center" Margin="0,0,0,18"
                   Text="BGX IT 内部系统 · 账号或登录问题请联系 IT 部门"
                   FontSize="{StaticResource FontSizeTiny}" Foreground="{StaticResource BrushTextLow}" />
    </Grid>
</Window>
```

## File: ITAssetManager.Wpf/LoginWindow.xaml.cs
```csharp
using System.Windows;
using System.Windows.Input;
using ITAssetManager;

namespace ITAssetManager.Wpf
{
    public partial class LoginWindow : Window
    {
        private readonly UserRepository _userRepository = new();

        public LoginWindow()
        {
            InitializeComponent();
        }

        private async void BtnLogin_Click(object sender, RoutedEventArgs e)
        {
            await TryLoginAsync();
        }

        private async void TxtPassword_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                await TryLoginAsync();
            }
        }

        private async Task TryLoginAsync()
        {
            string username = txtUsername.Text.Trim();
            string password = txtPassword.Password.Trim();

            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
            {
                MessageBox.Show("请输入账号和密码！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            btnLogin.IsEnabled = false;
            txtLoginLabel.Text = "登录中...";

            try
            {
                User? user = await _userRepository.AuthenticateAsync(username, password);

                if (user != null)
                {
                    CurrentUser.Username = user.Username;
                    CurrentUser.RealName = user.RealName;
                    CurrentUser.Role = user.Role;

                    DialogResult = true;
                    Close();
                }
                else
                {
                    MessageBox.Show("账号或密码错误，请重新输入！", "登录失败",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                AppLogger.Error("登录", ex); // 登录是连接问题的高发口，落盘便于定位
                MessageBox.Show("登录过程发生错误：" + ex.Message, "系统错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnLogin.IsEnabled = true;
                txtLoginLabel.Text = "登录";
            }
        }
    }
}
```

## File: ITAssetManager.Wpf/QrCodeWindow.xaml
```
<Window x:Class="ITAssetManager.Wpf.QrCodeWindow"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="资产标签卡片" Width="720" Height="760"
        MinWidth="680" MinHeight="700"
        WindowStartupLocation="CenterOwner" Background="{StaticResource WindowBgBrush}"
        Loaded="Window_Loaded">
    <ScrollViewer VerticalScrollBarVisibility="Auto" HorizontalScrollBarVisibility="Auto">
        <StackPanel Margin="20,16,20,16">
            <TextBlock x:Name="lblTitle" Text="资产标签卡片" FontSize="{StaticResource FontSizeTitle}" FontWeight="Bold"
                       Foreground="{StaticResource TextBrush}" Margin="0,0,0,12" />

            <!-- 标签卡片（可切换规格，与 WinForms 版一致 600x320）：
                 打印/贴标场景，必须是浅底深字，故此处有意不引用暗色主题令牌（White/Navy/Black/#C0C0C0），
                 与 App 深色 UI 体系割裂属预期行为，请勿替换为主题色。 -->
            <Border x:Name="card" Width="600" Height="320" HorizontalAlignment="Center"
                    Background="White" BorderBrush="Navy" BorderThickness="4">
                <Grid>
                    <Grid.RowDefinitions>
                        <RowDefinition Height="50" />
                        <RowDefinition Height="*" />
                    </Grid.RowDefinitions>
                    <!-- 顶部标题栏 -->
                    <Border Grid.Row="0" Background="Navy">
                        <TextBlock Text="BGX IT 固定资产标识卡" FontSize="{StaticResource FontSizeTitle}" FontWeight="Bold"
                                   Foreground="White" HorizontalAlignment="Center" VerticalAlignment="Center" />
                    </Border>
                    <!-- 内容：二维码 + 字段 -->
                    <Grid Grid.Row="1" Margin="18,10,18,10">
                        <Grid.ColumnDefinitions>
                            <ColumnDefinition Width="180" />
                            <ColumnDefinition Width="*" />
                        </Grid.ColumnDefinitions>
                        <Border Grid.Column="0" BorderBrush="#C0C0C0" BorderThickness="1" Padding="6"
                                HorizontalAlignment="Left" VerticalAlignment="Top">
                            <Image x:Name="imgQR" Width="164" Height="164" Stretch="Uniform" />
                        </Border>
                        <Grid Grid.Column="1" Margin="14,2,0,2">
                            <Grid.ColumnDefinitions>
                                <ColumnDefinition Width="76" />
                                <ColumnDefinition Width="*" />
                            </Grid.ColumnDefinitions>
                            <Grid.RowDefinitions>
                                <RowDefinition Height="*" />
                                <RowDefinition Height="*" />
                                <RowDefinition Height="*" />
                                <RowDefinition Height="*" />
                                <RowDefinition Height="*" />
                                <RowDefinition Height="*" />
                            </Grid.RowDefinitions>
                            <TextBlock Grid.Row="0" Grid.Column="0" Text="资产编号：" FontSize="13" FontWeight="Bold"
                                       Foreground="Black" VerticalAlignment="Center" />
                            <TextBlock Grid.Row="0" Grid.Column="1" x:Name="txtSwNo" FontSize="13" FontWeight="Bold"
                                       Foreground="#003366" VerticalAlignment="Center" TextTrimming="CharacterEllipsis" />
                            <TextBlock Grid.Row="1" Grid.Column="0" Text="设备型号：" FontSize="13" FontWeight="Bold"
                                       Foreground="Black" VerticalAlignment="Center" />
                            <TextBlock Grid.Row="1" Grid.Column="1" x:Name="txtModel" FontSize="13"
                                       Foreground="Black" VerticalAlignment="Center" TextTrimming="CharacterEllipsis" />
                            <TextBlock Grid.Row="2" Grid.Column="0" Text="序 列 号：" FontSize="13" FontWeight="Bold"
                                       Foreground="Black" VerticalAlignment="Center" />
                            <TextBlock Grid.Row="2" Grid.Column="1" x:Name="txtSn" FontSize="13"
                                       Foreground="Black" VerticalAlignment="Center" TextTrimming="CharacterEllipsis" />
                            <TextBlock Grid.Row="3" Grid.Column="0" Text="品    牌：" FontSize="13" FontWeight="Bold"
                                       Foreground="Black" VerticalAlignment="Center" />
                            <TextBlock Grid.Row="3" Grid.Column="1" x:Name="txtBrand" FontSize="13"
                                       Foreground="Black" VerticalAlignment="Center" TextTrimming="CharacterEllipsis" />
                            <TextBlock Grid.Row="4" Grid.Column="0" Text="责 任 人：" FontSize="13" FontWeight="Bold"
                                       Foreground="Black" VerticalAlignment="Center" />
                            <TextBlock Grid.Row="4" Grid.Column="1" x:Name="txtOwner" FontSize="13"
                                       Foreground="Black" VerticalAlignment="Center" TextTrimming="CharacterEllipsis" />
                            <TextBlock Grid.Row="5" Grid.Column="0" Text="使用部门：" FontSize="13" FontWeight="Bold"
                                       Foreground="Black" VerticalAlignment="Center" />
                            <TextBlock Grid.Row="5" Grid.Column="1" x:Name="txtDept" FontSize="13"
                                       Foreground="Black" VerticalAlignment="Center" TextTrimming="CharacterEllipsis" />
                        </Grid>
                    </Grid>
                </Grid>
            </Border>

            <!-- 控制面板：二维码内容 / 容错级别 / 规格 / 份数 -->
            <Border Background="{StaticResource CardBrush}" BorderBrush="{StaticResource BorderBrush}"
                    BorderThickness="1" CornerRadius="10" Padding="14,12" Margin="0,14,0,0">
                <Grid>
                    <Grid.ColumnDefinitions>
                        <ColumnDefinition Width="*" />
                        <ColumnDefinition Width="Auto" />
                        <ColumnDefinition Width="*" />
                    </Grid.ColumnDefinitions>
                    <StackPanel Grid.Column="0">
                        <TextBlock Text="二维码内容（勾选后即时重生成）" Style="{StaticResource FieldLabel}" />
                        <CheckBox x:Name="chkSwNo" Content="资产编号" Checked="Chk_Changed" Unchecked="Chk_Changed"
                                  Margin="0,8,0,0" />
                        <CheckBox x:Name="chkSn" Content="序列号" Checked="Chk_Changed" Unchecked="Chk_Changed" />
                        <CheckBox x:Name="chkOwner" Content="姓名" Checked="Chk_Changed" Unchecked="Chk_Changed" />
                        <CheckBox x:Name="chkDept" Content="部门" Checked="Chk_Changed" Unchecked="Chk_Changed" />
                    </StackPanel>
                    <Border Grid.Column="1" Width="1" Background="{StaticResource BorderBrush}" Margin="16,4" />
                    <StackPanel Grid.Column="2">
                        <TextBlock Text="容错级别" Style="{StaticResource FieldLabel}" />
                        <ComboBox x:Name="cbEcc" Width="160" Height="30" SelectionChanged="CbEcc_SelectionChanged"
                                  HorizontalAlignment="Left" />
                        <TextBlock Text="标签规格" Style="{StaticResource FieldLabel}" Margin="0,10,0,0" />
                        <ComboBox x:Name="cbSize" Width="160" Height="30" SelectionChanged="CbSize_SelectionChanged"
                                  HorizontalAlignment="Left" />
                        <TextBlock Text="打印份数" Style="{StaticResource FieldLabel}" Margin="0,10,0,0" />
                        <TextBox x:Name="txtCopies" Width="160" Height="30" HorizontalAlignment="Left"
                                 VerticalContentAlignment="Center" ToolTip="打印标签时重复输出该份数" />
                    </StackPanel>
                </Grid>
            </Border>

            <!-- 二维码内容预览（所见即所得，可选中复制） -->
            <TextBox x:Name="txtPayload" IsReadOnly="True" TextWrapping="Wrap" Height="58"
                     FontFamily="Consolas, Microsoft YaHei UI" FontSize="{StaticResource FontSizeSmall}"
                     Background="{StaticResource InputBgBrush}" BorderBrush="{StaticResource BorderBrush}"
                     Margin="0,12,0,0" ToolTip="二维码实际编码的文本内容" />

            <!-- 操作按钮 -->
            <StackPanel Orientation="Horizontal" HorizontalAlignment="Center" Margin="0,16,0,0">
                <Button Style="{StaticResource PrimaryButton}" Width="120" Height="36" Margin="0,0,10,0"
                        Click="BtnSave_Click" Content="保存 PNG" />
                <Button Style="{StaticResource PrimaryButton}" Width="120" Height="36" Margin="0,0,10,0"
                        Click="BtnCopy_Click" Content="复制图片" />
                <Button Style="{StaticResource PrimaryButton}" Width="110" Height="36" Margin="0,0,10,0"
                        Click="BtnCopyText_Click" Content="复制内容" />
                <Button Style="{StaticResource PrimaryButton}" Width="110" Height="36" Margin="0,0,10,0"
                        Click="BtnPreview_Click" Content="打印预览" />
                <Button Style="{StaticResource PrimaryButton}" Width="120" Height="36" Margin="0,0,10,0"
                        Click="BtnPrint_Click" Content="打印标签" />
                <Button Content="关闭" Style="{StaticResource SecondaryButton}" Width="90" Height="36"
                        Click="BtnClose_Click" />
            </StackPanel>
        </StackPanel>
    </ScrollViewer>
</Window>
```

## File: ITAssetManager.Wpf/QrCodeWindow.xaml.cs
```csharp
using System.Data;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Xps;
using System.Windows.Xps.Packaging;
using ITAssetManager;
using Microsoft.Data.SqlClient;
using Microsoft.Win32;
using QRCoder;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 资产标签卡片：二维码 + 设备信息合成标签。
    /// 支持：二维码内容字段定制（勾选即重生成）/ 容错级别选择 / 标签规格切换 / 打印份数 /
    /// 保存 PNG / 复制图片 / 复制内容 / 打印预览 / 直接打印。
    /// </summary>
    public partial class QrCodeWindow : Window
    {
        private readonly string _swNo;
        private string _sn = "未填写";
        private string _owner = "未指定";
        private string _dept = "未指定";

        /// <summary>可选的标签规格（宽 × 高，打印贴标时按实际纸张缩放）</summary>
        private sealed record CardSize(string Label, double W, double H);

        private static readonly CardSize[] Sizes =
        {
            new("标准标签 600×320", 600, 320),
            new("小号标签 480×256", 480, 256),
            new("大号标签 800×426", 800, 426),
        };

        public QrCodeWindow(string targetSwNo)
        {
            InitializeComponent();
            _swNo = targetSwNo;
            Title = $"资产标签卡片 - [{targetSwNo}]";
            lblTitle.Text = $"资产标签卡片 - [{targetSwNo}]";

            cbEcc.ItemsSource = new[] { "L（低）", "M（中）", "Q（较高）", "H（高）" };
            cbEcc.SelectedIndex = 2; // Q：与原 WinForms 版一致
            cbSize.ItemsSource = Sizes.Select(s => s.Label).ToList();
            cbSize.SelectedIndex = 0;
            txtCopies.Text = "1";
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                string sql = "SELECT SW_No, Model, [Host_SN], Owner_Chinese_Name, Department, Brand " +
                             "FROM Assets_Master WHERE SW_No = @swNo";
                DataTable dt = await SqlHelper.ExecuteTableAsync(sql, new SqlParameter("@swNo", _swNo));

                if (dt == null || dt.Rows.Count == 0)
                {
                    MessageBox.Show("未找到该设备的数据，无法生成标签！", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                    Close();
                    return;
                }

                DataRow row = dt.Rows[0];
                string model = row["Model"]?.ToString() ?? "未填写";
                _sn = row["Host_SN"]?.ToString() ?? "未填写";
                _owner = row["Owner_Chinese_Name"]?.ToString() ?? "未指定";
                _dept = row["Department"]?.ToString() ?? "未指定";
                string brand = row["Brand"]?.ToString() ?? "未填写";

                txtSwNo.Text = _swNo;
                txtModel.Text = model;
                txtSn.Text = _sn;
                txtBrand.Text = brand;
                txtOwner.Text = _owner;
                txtDept.Text = _dept;

                // 默认全选，触发即时重生成
                chkSwNo.IsChecked = true;
                chkSn.IsChecked = true;
                chkOwner.IsChecked = true;
                chkDept.IsChecked = true;

                RegenerateQrCode();
            }
            catch (Exception ex)
            {
                MessageBox.Show("生成标签失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ==================== 二维码内容 ====================

        /// <summary>根据勾选字段拼接二维码编码文本（所见即所得）</summary>
        private string BuildPayload()
        {
            var lines = new System.Collections.Generic.List<string>();
            if (chkSwNo.IsChecked == true) lines.Add($"资产编号:{_swNo}");
            if (chkSn.IsChecked == true) lines.Add($"序列号:{_sn}");
            if (chkOwner.IsChecked == true) lines.Add($"姓名:{_owner}");
            if (chkDept.IsChecked == true) lines.Add($"部门:{_dept}");
            return string.Join(Environment.NewLine, lines);
        }

        /// <summary>按当前容错级别与内容重新生成二维码（QRCoder PNG 输出，避免 System.Drawing 依赖）</summary>
        private void RegenerateQrCode()
        {
            if (!IsLoaded) return;

            string payload = BuildPayload();
            txtPayload.Text = payload;

            if (string.IsNullOrWhiteSpace(payload))
            {
                imgQR.Source = null;
                return;
            }

            QRCodeGenerator.ECCLevel level = cbEcc.SelectedIndex switch
            {
                0 => QRCodeGenerator.ECCLevel.L,
                1 => QRCodeGenerator.ECCLevel.M,
                3 => QRCodeGenerator.ECCLevel.H,
                _ => QRCodeGenerator.ECCLevel.Q,
            };

            using (QRCodeGenerator qr = new QRCodeGenerator())
            using (PngByteQRCode png = new PngByteQRCode(qr.CreateQrCode(payload, level)))
            {
                byte[] bytes = png.GetGraphic(12);
                using MemoryStream ms = new(bytes);
                BitmapImage bmp = new();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.StreamSource = ms;
                bmp.EndInit();
                bmp.Freeze();
                imgQR.Source = bmp;
            }
        }

        private void Chk_Changed(object sender, RoutedEventArgs e) => RegenerateQrCode();

        private void CbEcc_SelectionChanged(object sender, SelectionChangedEventArgs e) => RegenerateQrCode();

        private void CbSize_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (cbSize.SelectedIndex >= 0 && cbSize.SelectedIndex < Sizes.Length)
            {
                CardSize s = Sizes[cbSize.SelectedIndex];
                card.Width = s.W;
                card.Height = s.H;
            }
        }

        /// <summary>把标签卡片渲染为位图（用于保存/复制/打印），尺寸随当前规格动态计算</summary>
        private RenderTargetBitmap RenderCard()
        {
            const double dpi = 96;
            double w = card.Width;
            double h = card.Height;
            if (w <= 0 || h <= 0)
            {
                w = 600;
                h = 320;
            }

            RenderTargetBitmap rtb = new RenderTargetBitmap((int)Math.Round(w), (int)Math.Round(h), dpi, dpi, PixelFormats.Pbgra32);
            rtb.Render(card);
            rtb.Freeze(); // 跨线程使用（Clipboard/打印），并释放动态资源
            return rtb;
        }

        /// <summary>读取打印份数（1~99，非法输入回退为 1）</summary>
        private int GetCopies()
        {
            return int.TryParse(txtCopies.Text, out int n) && n >= 1 && n <= 99 ? n : 1;
        }

        // ==================== 操作 ====================

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            SaveFileDialog sfd = new SaveFileDialog
            {
                Filter = "PNG 图片 (*.png)|*.png",
                FileName = $"资产标签_{_swNo}.png"
            };

            if (sfd.ShowDialog(this) == true)
            {
                try
                {
                    PngBitmapEncoder encoder = new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(RenderCard()));
                    using (FileStream fs = new FileStream(sfd.FileName, FileMode.Create))
                    {
                        encoder.Save(fs);
                    }
                    MessageBox.Show("资产标签图片保存成功！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("保存失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void BtnCopy_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Clipboard.SetImage(RenderCard());
                MessageBox.Show("标签图片已成功复制到剪贴板！\n你可以直接在微信/钉钉/Word 中按 Ctrl + V 粘贴。",
                    "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("复制失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnCopyText_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtPayload.Text))
            {
                MessageBox.Show("当前二维码内容为空，无可复制文本。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                Clipboard.SetText(txtPayload.Text);
                MessageBox.Show("二维码内容已复制到剪贴板！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("复制失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>打印预览：经 XPS 序列化后在 DocumentViewer 中分页浏览</summary>
        private void BtnPreview_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                PrintDialog dlg = new PrintDialog();
                if (dlg.ShowDialog() != true) return;

                string tmp = Path.Combine(Path.GetTempPath(), $"AssetLabel_{_swNo}_{Guid.NewGuid():N}.xps");
                try
                {
                    UpdateLayout();
                    using (XpsDocument xps = new XpsDocument(tmp, FileAccess.ReadWrite))
                    {
                        XpsDocumentWriter writer = XpsDocument.CreateXpsDocumentWriter(xps);
                        writer.Write(card, dlg.PrintTicket);

                        FixedDocumentSequence? seq = xps.GetFixedDocumentSequence();
                        if (seq == null)
                        {
                            MessageBox.Show("生成打印预览失败，请重试。", "提示",
                                MessageBoxButton.OK, MessageBoxImage.Information);
                            return;
                        }

                        Window preview = new Window
                        {
                            Title = $"打印预览 - {_swNo}",
                            Width = 860,
                            Height = 680,
                            WindowStartupLocation = WindowStartupLocation.CenterOwner,
                            Owner = this,
                            Content = new DocumentViewer { Document = seq }
                        };
                        preview.ShowDialog();
                    }
                }
                finally
                {
                    if (File.Exists(tmp))
                    {
                        try { File.Delete(tmp); }
                        catch (IOException) { /* 预览窗口已关闭，忽略清理失败 */ }
                        catch (UnauthorizedAccessException) { }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("打印预览失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnPrint_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                PrintDialog dlg = new PrintDialog();
                if (dlg.ShowDialog() == true)
                {
                    int copies = GetCopies();
                    for (int i = 0; i < copies; i++)
                    {
                        dlg.PrintVisual(card, $"IT 资产标签 - {_swNo}");
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("打印过程发生错误：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
```

## File: ITAssetManager.Wpf/RecycleBinWindow.xaml
```
<Window x:Class="ITAssetManager.Wpf.RecycleBinWindow"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="回收站" Width="1000" Height="600"
        WindowStartupLocation="CenterOwner" Loaded="Window_Loaded" Background="{StaticResource WindowBgBrush}">
    <Grid Margin="16">
        <Grid.RowDefinitions>
            <RowDefinition Height="Auto" />
            <RowDefinition Height="*" />
            <RowDefinition Height="Auto" />
        </Grid.RowDefinitions>
        <TextBlock Text="回收站（软删除的设备，可恢复或彻底删除）" FontSize="{StaticResource FontSizeTitle}" FontWeight="Bold"
                   Foreground="{StaticResource TextBrush}" Margin="0,0,0,12" />
        <Border Grid.Row="1" Background="{StaticResource CardBrush}" BorderBrush="{StaticResource BorderBrush}"
                BorderThickness="1" CornerRadius="14">
            <Grid>
                <DataGrid x:Name="dgvRecycleBin" AutoGenerateColumns="False" IsReadOnly="True"
                      HeadersVisibility="Column" GridLinesVisibility="Horizontal"
                      HorizontalGridLinesBrush="{StaticResource GridLineBrush}"
                      BorderThickness="0" Background="{StaticResource CardBrush}"
                      CanUserSortColumns="True" EnableRowVirtualization="True">
                <DataGrid.Columns>
                    <DataGridTextColumn Header="资产编号" Binding="{Binding 资产编号}" Width="120" />
                    <DataGridTextColumn Header="姓名" Binding="{Binding 姓名}" Width="90" />
                    <DataGridTextColumn Header="使用部门" Binding="{Binding 使用部门}" Width="120" />
                    <DataGridTextColumn Header="主机名" Binding="{Binding 主机名}" Width="120" />
                    <DataGridTextColumn Header="状态" Binding="{Binding 状态}" Width="80" />
                    <DataGridTextColumn Header="设备类型" Binding="{Binding 设备类型}" Width="100" />
                    <DataGridTextColumn Header="厂区" Binding="{Binding 厂区}" Width="70" />
                    <DataGridTextColumn Header="品牌" Binding="{Binding 品牌}" Width="100" />
                    <DataGridTextColumn Header="型号" Binding="{Binding 型号}" Width="120" />
                    <DataGridTextColumn Header="删除时间" Binding="{Binding 删除时间, StringFormat=yyyy-MM-dd HH:mm}" Width="150" />
                </DataGrid.Columns>
            </DataGrid>
            <TextBlock Style="{StaticResource EmptyHint}" Text="回收站是空的"
                       Visibility="{Binding Items.Count, ElementName=dgvRecycleBin, Converter={StaticResource CountToVis}}" />
            </Grid>
        </Border>
        <StackPanel Grid.Row="2" Orientation="Horizontal" HorizontalAlignment="Right" Margin="0,12,0,0">
            <Button Style="{StaticResource SecondaryButton}" Width="90" Height="36" Margin="0,0,10,0"
                    Click="BtnRefresh_Click" Content="刷新" />
            <Button Style="{StaticResource PrimaryButton}" Width="110" Height="36" Margin="0,0,10,0"
                    Click="BtnRestore_Click" Content="恢复设备" />
            <Button Style="{StaticResource SecondaryButton}" Width="110" Height="36"
                    Click="BtnPurge_Click" Content="彻底删除" />
        </StackPanel>
    </Grid>
</Window>
```

## File: ITAssetManager.Wpf/RecycleBinWindow.xaml.cs
```csharp
using System.Data;
using System.Windows;
using System.Windows.Controls;
using ITAssetManager;
using ITAssetManager.Wpf.Utils;

namespace ITAssetManager.Wpf
{
    /// <summary>回收站：查看软删除设备，支持恢复与彻底删除（含历史日志清理）。</summary>
    public partial class RecycleBinWindow : Window
    {
        private readonly AssetRepository _assetRepository = new AssetRepository();

        public RecycleBinWindow()
        {
            InitializeComponent();
            GridLayoutStore.Register(this);
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            await LoadRecycleBinAsync();
        }

        private async Task LoadRecycleBinAsync()
        {
            try
            {
                DataTable dt = await _assetRepository.GetRecycleBinAssetsAsync();
                dgvRecycleBin.ItemsSource = dt.DefaultView;
            }
            catch (Exception ex)
            {
                MessageBox.Show("回收站加载失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private string? SelectedSwNo()
        {
            if (dgvRecycleBin.SelectedItem is DataRowView row)
            {
                return row["资产编号"]?.ToString();
            }
            MessageBox.Show("请先选中要操作的设备！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            return null;
        }

        private async void BtnRestore_Click(object sender, RoutedEventArgs e)
        {
            string? swNo = SelectedSwNo();
            if (string.IsNullOrEmpty(swNo)) return;

            if (MessageBox.Show($"确定要恢复设备【{swNo}】吗？", "恢复确认",
                    MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                int rows = await _assetRepository.RestoreAssetAsync(swNo);
                if (rows > 0)
                {
                    await SqlHelper.WriteLogAsync(swNo, "恢复设备", "从回收站恢复设备", CurrentUser.RealName ?? "IT管理员");
                    MessageBox.Show("设备已恢复！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    await LoadRecycleBinAsync();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("恢复失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnPurge_Click(object sender, RoutedEventArgs e)
        {
            string? swNo = SelectedSwNo();
            if (string.IsNullOrEmpty(swNo)) return;

            if (MessageBox.Show($"确定要彻底删除设备【{swNo}】吗？\n此操作不可恢复，将同时清除该设备的历史日志！",
                    "彻底删除确认", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                int rows = await _assetRepository.PurgeAssetAsync(swNo);
                if (rows > 0)
                {
                    await SqlHelper.WriteLogAsync(swNo, "彻底删除", "从回收站彻底删除设备", CurrentUser.RealName ?? "IT管理员");
                    MessageBox.Show("设备已彻底删除！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    await LoadRecycleBinAsync();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("彻底删除失败：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnRefresh_Click(object sender, RoutedEventArgs e)
        {
            await LoadRecycleBinAsync();
        }
    }
}
```

## File: ITAssetManager.Wpf/TransferWindow.xaml
```
<Window x:Class="ITAssetManager.Wpf.TransferWindow"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        xmlns:utils="clr-namespace:ITAssetManager.Wpf.Utils"
        Title="设备转移办理" Width="600" Height="680"
        WindowStartupLocation="CenterOwner" ResizeMode="NoResize" Loaded="Window_Loaded"
        Background="{StaticResource WindowBgBrush}">
    <StackPanel Margin="24,16,24,16">
        <TextBlock x:Name="lblTitle" Text="设备转移办理" FontSize="{StaticResource FontSizeTitle}" FontWeight="Bold"
                   Foreground="{StaticResource TextBrush}" Margin="0,0,0,14" />

        <!-- 原设备信息 -->
        <GroupBox Header="原设备信息（只读）" Foreground="{StaticResource MutedTextBrush}" FontSize="{StaticResource FontSizeSmall}">
            <Grid Margin="10">
                <Grid.ColumnDefinitions>
                    <ColumnDefinition Width="*" />
                    <ColumnDefinition Width="12" />
                    <ColumnDefinition Width="*" />
                </Grid.ColumnDefinitions>
                <Grid.RowDefinitions>
                    <RowDefinition Height="Auto" />
                    <RowDefinition Height="Auto" />
                    <RowDefinition Height="Auto" />
                </Grid.RowDefinitions>
                <StackPanel Grid.Column="0">
                    <TextBlock Text="资产编号" Style="{StaticResource FieldLabel}" />
                    <TextBox x:Name="txtSWNo" Style="{StaticResource FieldInput}" IsReadOnly="True" />
                </StackPanel>
                <StackPanel Grid.Column="2">
                    <TextBlock Text="主机名" Style="{StaticResource FieldLabel}" />
                    <TextBox x:Name="txtHostName" Style="{StaticResource FieldInput}" IsReadOnly="True" />
                </StackPanel>
                <StackPanel Grid.Column="0" Grid.Row="1" Margin="0,10,0,0">
                    <TextBlock Text="转出人（原负责人）" Style="{StaticResource FieldLabel}" />
                    <TextBox x:Name="txtFromOwner" Style="{StaticResource FieldInput}" IsReadOnly="True" />
                </StackPanel>
                <StackPanel Grid.Column="2" Grid.Row="1" Margin="0,10,0,0">
                    <TextBlock Text="原部门" Style="{StaticResource FieldLabel}" />
                    <TextBox x:Name="txtFromDept" Style="{StaticResource FieldInput}" IsReadOnly="True" />
                </StackPanel>
                <StackPanel Grid.Column="0" Grid.Row="2" Margin="0,10,0,0">
                    <TextBlock Text="转出人工号" Style="{StaticResource FieldLabel}" />
                    <TextBox x:Name="txtFromEmpNo" Style="{StaticResource FieldInput}" />
                </StackPanel>
                <StackPanel Grid.Column="2" Grid.Row="2" Margin="0,10,0,0">
                    <TextBlock Text="转出日期" Style="{StaticResource FieldLabel}" />
                    <DatePicker x:Name="dpFromDate" Height="32" FontSize="{StaticResource FontSizeBody}" />
                </StackPanel>
            </Grid>
        </GroupBox>

        <!-- 接收信息 -->
        <GroupBox Header="接收信息（转入）" Foreground="{StaticResource MutedTextBrush}" FontSize="{StaticResource FontSizeSmall}" Margin="0,12,0,0">
            <StackPanel Margin="10">
                <TextBlock Text="接收人姓名 *" Style="{StaticResource FieldLabel}" />
                <TextBox x:Name="txtToOwner" Style="{StaticResource FieldInput}" />
                <Grid Margin="0,10,0,0">
                    <Grid.ColumnDefinitions>
                        <ColumnDefinition Width="*" />
                        <ColumnDefinition Width="12" />
                        <ColumnDefinition Width="*" />
                    </Grid.ColumnDefinitions>
                    <StackPanel Grid.Column="0">
                        <TextBlock Text="接收人工号" Style="{StaticResource FieldLabel}" />
                        <TextBox x:Name="txtToEmpNo" Style="{StaticResource FieldInput}" />
                    </StackPanel>
                    <StackPanel Grid.Column="2">
                        <TextBlock Text="接收人职位" Style="{StaticResource FieldLabel}" />
                        <TextBox x:Name="txtToTitle" Style="{StaticResource FieldInput}" />
                    </StackPanel>
                </Grid>
                <Grid Margin="0,10,0,0">
                    <Grid.ColumnDefinitions>
                        <ColumnDefinition Width="*" />
                        <ColumnDefinition Width="12" />
                        <ColumnDefinition Width="*" />
                    </Grid.ColumnDefinitions>
                    <StackPanel Grid.Column="0">
                        <TextBlock Text="接收部门" Style="{StaticResource FieldLabel}" />
                        <ComboBox x:Name="cmbToDept" Style="{StaticResource FieldCombo}" IsEditable="True" utils:ComboBehavior.OpenOnClick="True" />
                    </StackPanel>
                    <StackPanel Grid.Column="2">
                        <TextBlock Text="接收日期" Style="{StaticResource FieldLabel}" />
                        <DatePicker x:Name="dpToDate" Height="32" FontSize="{StaticResource FontSizeBody}" />
                    </StackPanel>
                </Grid>
                <StackPanel Margin="0,10,0,0">
                    <TextBlock Text="备注" Style="{StaticResource FieldLabel}" />
                    <TextBox x:Name="txtRemark" Style="{StaticResource FieldInput}" Height="60"
                             TextWrapping="Wrap" AcceptsReturn="True" VerticalContentAlignment="Top" />
                </StackPanel>
            </StackPanel>
        </GroupBox>

        <StackPanel Orientation="Horizontal" HorizontalAlignment="Right" Margin="0,20,0,0">
            <Button Content="取消" Width="90" Height="36" Margin="0,0,10,0"
                    Style="{StaticResource SecondaryButton}" IsCancel="True" Click="BtnCancel_Click" />
            <Button x:Name="btnSubmit" Content="确认转移" Width="120" Height="36" IsDefault="True"
                    Style="{StaticResource PrimaryButton}" Click="BtnSubmit_Click" />
        </StackPanel>
    </StackPanel>
</Window>
```

## File: ITAssetManager.Wpf/TransferWindow.xaml.cs
```csharp
using System.Data;
using System.Windows;
using ITAssetManager;
using Microsoft.Data.SqlClient;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 设备转移办理：加载原设备信息，填写接收信息后调用仓储事务完成转移并写日志。
    /// </summary>
    public partial class TransferWindow : Window
    {
        private readonly string _swNo;
        private readonly AssetRepository _assetRepository = new AssetRepository();
        private readonly DictRepository _dictRepository = new DictRepository();

        public TransferWindow(string targetSwNo)
        {
            InitializeComponent();
            _swNo = targetSwNo;
            Title = $"设备转移办理 - [{targetSwNo}]";
            lblTitle.Text = $"设备转移办理 - [{targetSwNo}]";
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                // 接收部门下拉：字典 + 库中历史部门合并
                List<string> depts = new List<string>();
                depts.AddRange(await _dictRepository.GetItemsAsync(DictRepository.TypeDepartment));
                try
                {
                    DataTable dt = await _assetRepository.GetDistinctOptionsAsync("Department");
                    foreach (DataRow row in dt.Rows)
                    {
                        string? v = row["OptionValue"]?.ToString();
                        if (!string.IsNullOrEmpty(v) && !depts.Contains(v)) depts.Add(v);
                    }
                }
                catch { }
                cmbToDept.ItemsSource = depts.ToArray();

                // 默认日期为今天
                dpFromDate.SelectedDate = DateTime.Today;
                dpToDate.SelectedDate = DateTime.Today;

                // 加载原设备信息
                string sql = "SELECT SW_No, Host_Name, Owner_Chinese_Name, Department FROM Assets_Master WHERE SW_No = @swNo";
                DataTable info = await SqlHelper.ExecuteTableAsync(sql, new SqlParameter("@swNo", _swNo));

                if (info != null && info.Rows.Count > 0)
                {
                    DataRow row = info.Rows[0];
                    txtSWNo.Text = row["SW_No"]?.ToString() ?? "";
                    txtHostName.Text = row["Host_Name"]?.ToString() ?? "";
                    txtFromOwner.Text = row["Owner_Chinese_Name"]?.ToString() ?? "";
                    txtFromDept.Text = row["Department"]?.ToString() ?? "";
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("加载资产信息失败：" + ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnSubmit_Click(object sender, RoutedEventArgs e)
        {
            string toOwner = txtToOwner.Text.Trim();
            string toDept = cmbToDept.Text.Trim();

            if (string.IsNullOrEmpty(toOwner))
            {
                MessageBox.Show("请输入接收人姓名！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            btnSubmit.IsEnabled = false;

            try
            {
                bool success = await _assetRepository.TransferAssetAsync(
                    swNo: txtSWNo.Text,
                    hostName: txtHostName.Text,
                    fromOwner: txtFromOwner.Text,
                    fromEmpNo: txtFromEmpNo.Text.Trim(),
                    fromDept: txtFromDept.Text,
                    fromDate: dpFromDate.SelectedDate ?? DateTime.Today,
                    toOwner: toOwner,
                    toEmpNo: txtToEmpNo.Text.Trim(),
                    toTitle: txtToTitle.Text.Trim(),
                    toDept: toDept,
                    toDate: dpToDate.SelectedDate ?? DateTime.Today,
                    remark: txtRemark.Text.Trim(),
                    operatorName: CurrentUser.RealName ?? "Admin"
                );

                if (success)
                {
                    MessageBox.Show("设备转移办理成功！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
                    DialogResult = true;
                    Close();
                }
                else
                {
                    MessageBox.Show("转移办理失败：资产不存在、已删除或已【报废】，本次转移未生效。", "提示",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("转移办理失败（事务已安全回滚）：" + ex.Message, "系统错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnSubmit.IsEnabled = true;
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
```

## File: ITAssetManager.Wpf/WorkOrderWindow.xaml
```
<Window x:Class="ITAssetManager.Wpf.WorkOrderWindow"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="IT 维修工单登记" Width="560" Height="620"
        WindowStartupLocation="CenterOwner" ResizeMode="NoResize"
        FocusManager.FocusedElement="{Binding ElementName=txtSWNo}" Loaded="Window_Loaded"
        Background="{StaticResource WindowBgBrush}">
    <ScrollViewer VerticalScrollBarVisibility="Auto">
        <StackPanel Margin="24,16,24,16">
            <TextBlock Text="维修工单登记" FontSize="{StaticResource FontSizeTitle}" FontWeight="Bold"
                       Foreground="{StaticResource TextBrush}" Margin="0,0,0,14" />

            <GroupBox Header="工单信息" Foreground="{StaticResource MutedTextBrush}" FontSize="{StaticResource FontSizeSmall}">
                <StackPanel Margin="10">
                    <Grid>
                        <Grid.ColumnDefinitions>
                            <ColumnDefinition Width="*" />
                            <ColumnDefinition Width="12" />
                            <ColumnDefinition Width="*" />
                        </Grid.ColumnDefinitions>
                        <StackPanel Grid.Column="0">
                            <TextBlock Text="资产编号" Style="{StaticResource FieldLabel}" />
                            <TextBox x:Name="txtSWNo" Style="{StaticResource FieldInput}" />
                        </StackPanel>
                        <StackPanel Grid.Column="2">
                            <TextBlock Text="报修人 *" Style="{StaticResource FieldLabel}" />
                            <TextBox x:Name="txtRequester" Style="{StaticResource FieldInput}" />
                        </StackPanel>
                    </Grid>
                    <Grid Margin="0,10,0,0">
                        <Grid.ColumnDefinitions>
                            <ColumnDefinition Width="*" />
                            <ColumnDefinition Width="12" />
                            <ColumnDefinition Width="*" />
                        </Grid.ColumnDefinitions>
                        <StackPanel Grid.Column="0">
                            <TextBlock Text="问题分类" Style="{StaticResource FieldLabel}" />
                            <ComboBox x:Name="cmbCategory" Style="{StaticResource FieldCombo}" />
                        </StackPanel>
                        <StackPanel Grid.Column="2" VerticalAlignment="Bottom">
                            <CheckBox x:Name="chkIsResolved" Content="是否已解决" FontSize="{StaticResource FontSizeBody}"
                                      VerticalAlignment="Center" Margin="0,0,0,8" />
                        </StackPanel>
                    </Grid>
                    <StackPanel Margin="0,10,0,0">
                        <TextBlock Text="故障现象 *" Style="{StaticResource FieldLabel}" />
                        <TextBox x:Name="txtSymptom" Height="70" AcceptsReturn="True"
                                 TextWrapping="Wrap" VerticalScrollBarVisibility="Auto"
                                 Style="{StaticResource FieldInput}" />
                    </StackPanel>
                    <StackPanel Margin="0,10,0,0">
                        <TextBlock Text="解决方案" Style="{StaticResource FieldLabel}" />
                        <TextBox x:Name="txtSolution" Height="70" AcceptsReturn="True"
                                 TextWrapping="Wrap" VerticalScrollBarVisibility="Auto"
                                 Style="{StaticResource FieldInput}" />
                    </StackPanel>
                    <StackPanel Margin="0,10,0,0">
                        <TextBlock Text="关键字标签（逗号分隔）" Style="{StaticResource FieldLabel}" />
                        <TextBox x:Name="txtKeywords" Style="{StaticResource FieldInput}" />
                    </StackPanel>
                </StackPanel>
            </GroupBox>

            <StackPanel Orientation="Horizontal" HorizontalAlignment="Right" Margin="0,20,0,0">
                <Button x:Name="btnCancel" Content="取消" Width="90" Height="36" Margin="0,0,10,0"
                        Style="{StaticResource SecondaryButton}" IsCancel="True" Click="BtnCancel_Click" />
                <Button x:Name="btnSave" Content="提交工单" Width="120" Height="36" IsDefault="True"
                        Style="{StaticResource PrimaryButton}" Click="BtnSave_Click" />
            </StackPanel>
        </StackPanel>
    </ScrollViewer>
</Window>
```

## File: ITAssetManager.Wpf/WorkOrderWindow.xaml.cs
```csharp
using System.Windows;
using ITAssetManager;

namespace ITAssetManager.Wpf
{
    /// <summary>
    /// 维修工单登记（迁移自 FormWorkOrder）。
    /// 录入报修信息后调用 WorkOrderRepository 落库，并联动资产变更履历。
    /// </summary>
    public partial class WorkOrderWindow : Window
    {
        private readonly string _defaultSwNo;
        private readonly WorkOrderRepository _workOrderRepository = new();

        /// <summary>可传入资产编号预填（如从资产右键/详情进入报修）</summary>
        public WorkOrderWindow(string swNo = "")
        {
            InitializeComponent();
            _defaultSwNo = swNo;

            cmbCategory.ItemsSource = new[]
            {
                "软件报错", "硬件故障", "网络连接", "系统蓝屏",
                "打印机/外设", "账号权限", "其他"
            };
            cmbCategory.SelectedIndex = 0;
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(_defaultSwNo))
            {
                txtSWNo.Text = _defaultSwNo;
                txtSWNo.IsReadOnly = true;
            }
        }

        private async void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            string requester = txtRequester.Text.Trim();
            string symptom = txtSymptom.Text.Trim();

            if (string.IsNullOrEmpty(requester) || string.IsNullOrEmpty(symptom))
            {
                MessageBox.Show("【报修人】和【故障现象】为必填项！", "提示",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            btnSave.IsEnabled = false;
            btnSave.Content = "提交中...";

            try
            {
                bool success = await _workOrderRepository.AddWorkOrderAsync(
                    swNo: txtSWNo.Text.Trim(),
                    requester: requester,
                    category: cmbCategory.Text,
                    symptom: symptom,
                    isResolved: chkIsResolved.IsChecked == true,
                    solution: txtSolution.Text.Trim(),
                    keywords: txtKeywords.Text.Trim(),
                    handler: CurrentUser.RealName ?? "IT运维"
                );

                if (success)
                {
                    MessageBox.Show("维修工单录入成功！知识库已更新。", "成功",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    DialogResult = true;
                    Close();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("工单保存失败：" + ex.Message, "错误",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnSave.IsEnabled = true;
                btnSave.Content = "提交工单";
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
```
