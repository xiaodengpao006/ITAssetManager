using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;

namespace ITAssetManager
{
    /// <summary>
    /// IT 运维实战手册与故障知识库仓储层 (SOP / Runbooks / Troubleshooting)
    /// </summary>
    public class KnowledgeBaseRepository
    {
        private static bool _schemaEnsured = false;
        private static readonly object _schemaLock = new();

        public async Task<bool> EnsureSchemaAsync()
        {
            if (_schemaEnsured) return true;

            try
            {
                await new WorkOrderRepository().EnsureSchemaAsync();

                string sql = @"
IF OBJECT_ID(N'dbo.IT_Knowledge_Articles') IS NULL
BEGIN
    CREATE TABLE dbo.IT_Knowledge_Articles (
        Article_ID         INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_IT_Knowledge_Articles PRIMARY KEY,
        Article_Code       NVARCHAR(50)  NOT NULL,
        Title              NVARCHAR(200) NOT NULL,
        Category           NVARCHAR(50)  NOT NULL,
        Target_Environment NVARCHAR(100) NULL,
        Keywords           NVARCHAR(300) NULL,
        Summary            NVARCHAR(500) NULL,
        Steps_Json         NVARCHAR(MAX) NOT NULL,
        View_Count         INT           NOT NULL CONSTRAINT DF_IT_KA_View DEFAULT(0),
        Author             NVARCHAR(50)  NOT NULL,
        Created_At         DATETIME2     NOT NULL CONSTRAINT DF_IT_KA_Created DEFAULT(GETDATE()),
        Updated_At         DATETIME2     NOT NULL CONSTRAINT DF_IT_KA_Updated DEFAULT(GETDATE())
    );
    CREATE INDEX IX_IT_KA_Cat ON dbo.IT_Knowledge_Articles(Category);
    CREATE INDEX IX_IT_KA_Title ON dbo.IT_Knowledge_Articles(Title);
END;

IF OBJECT_ID(N'dbo.IT_Knowledge_Attachments') IS NULL
BEGIN
    CREATE TABLE dbo.IT_Knowledge_Attachments (
        Attachment_ID INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_IT_Knowledge_Attachments PRIMARY KEY,
        Article_ID    INT NOT NULL,
        File_Name     NVARCHAR(255) NOT NULL,
        File_Size     BIGINT NOT NULL,
        File_Data     VARBINARY(MAX) NOT NULL,
        Uploaded_By   NVARCHAR(50) NOT NULL,
        Uploaded_At   DATETIME2 NOT NULL CONSTRAINT DF_IT_KA_Att_Date DEFAULT(GETDATE())
    );
    CREATE INDEX IX_IT_KA_Att_Art ON dbo.IT_Knowledge_Attachments(Article_ID);
END;

IF OBJECT_ID(N'dbo.IT_Knowledge_Notes') IS NULL
BEGIN
    CREATE TABLE dbo.IT_Knowledge_Notes (
        Note_ID     INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_IT_Knowledge_Notes PRIMARY KEY,
        Article_ID  INT NOT NULL,
        Author      NVARCHAR(50) NOT NULL,
        Note_Text   NVARCHAR(MAX) NOT NULL,
        Created_At  DATETIME2 NOT NULL CONSTRAINT DF_IT_KA_Note_Date DEFAULT(GETDATE())
    );
    CREATE INDEX IX_IT_KA_Note_Art ON dbo.IT_Knowledge_Notes(Article_ID);
END;

IF OBJECT_ID(N'dbo.IT_Knowledge_Revisions') IS NULL
BEGIN
    CREATE TABLE dbo.IT_Knowledge_Revisions (
        Revision_ID    INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_IT_Knowledge_Revisions PRIMARY KEY,
        Article_ID     INT NOT NULL,
        Revision_No    INT NOT NULL,
        Title          NVARCHAR(200) NOT NULL,
        Steps_Json     NVARCHAR(MAX) NOT NULL,
        Change_Summary NVARCHAR(500) NULL,
        Modified_By    NVARCHAR(50) NOT NULL,
        Modified_At    DATETIME2 NOT NULL CONSTRAINT DF_IT_KA_Rev_Date DEFAULT(GETDATE())
    );
    CREATE INDEX IX_IT_KA_Rev_Art ON dbo.IT_Knowledge_Revisions(Article_ID);
END;";
                await SqlHelper.ExecuteNonQueryAsync(sql);

                _schemaEnsured = true;

                // 首次若无数据，自动播种高质量真实企业级 IT 运维 SOP 手册
                await SeedInitialArticlesIfEmptyAsync();
                return true;
            }
            catch (Exception ex)
            {
                AppLogger.Error("KnowledgeBaseRepository.EnsureSchemaAsync", ex);
                return false;
            }
        }

        /// <summary>
        /// 多维度模糊检索 IT 实战手册（支持按关键字、分词、分类、标签综合检索）
        /// </summary>
        public async Task<List<KnowledgeArticle>> GetArticlesAsync(string? keyword = null, string? category = null, string? tag = null)
        {
            await EnsureSchemaAsync();

            string sql = @"
SELECT 
    Article_ID,
    Article_Code,
    Title,
    Category,
    Target_Environment,
    Keywords,
    Summary,
    Steps_Json,
    View_Count,
    Author,
    Created_At,
    Updated_At
FROM dbo.IT_Knowledge_Articles WITH (NOLOCK)
WHERE 1=1";

            var paramList = new List<SqlParameter>();

            // 分类筛选
            if (!string.IsNullOrWhiteSpace(category) && category != "全部")
            {
                sql += " AND Category = @cat";
                paramList.Add(new SqlParameter("@cat", category.Trim()));
            }

            // 标签筛选
            if (!string.IsNullOrWhiteSpace(tag))
            {
                sql += " AND Keywords LIKE @tag";
                paramList.Add(new SqlParameter("@tag", "%" + tag.Trim() + "%"));
            }

            // 关键字模糊全文与分词检索
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var tokens = keyword.Split(new[] { ' ', '+', ',', '，' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < tokens.Length; i++)
                {
                    string pName = $"@tok{i}";
                    sql += $" AND (Title LIKE {pName} OR Summary LIKE {pName} OR Keywords LIKE {pName} OR Target_Environment LIKE {pName} OR Category LIKE {pName} OR Steps_Json LIKE {pName})";
                    paramList.Add(new SqlParameter(pName, "%" + tokens[i] + "%"));
                }
            }

            sql += " ORDER BY Updated_At DESC, Article_ID DESC";

            DataTable dt = await SqlHelper.ExecuteTableAsync(sql, paramList.ToArray());
            var list = new List<KnowledgeArticle>();
            foreach (DataRow row in dt.Rows)
            {
                list.Add(MapArticleRow(row));
            }
            return list;
        }

        /// <summary>
        /// 获取单篇手册完整详情并原子增加阅读次数（含关联附件与一线笔记）
        /// </summary>
        public async Task<KnowledgeArticle?> GetArticleByIdAsync(int articleId)
        {
            await EnsureSchemaAsync();

            // 递增浏览计数（容错记录，不产生未观察任务异常）
            try
            {
                await SqlHelper.ExecuteNonQueryAsync(
                    "UPDATE dbo.IT_Knowledge_Articles SET View_Count = View_Count + 1 WHERE Article_ID = @id",
                    new SqlParameter("@id", articleId));
            }
            catch (Exception ex)
            {
                AppLogger.Warn("KnowledgeBaseRepository.IncrementViewCount", ex);
            }

            string sql = "SELECT * FROM dbo.IT_Knowledge_Articles WHERE Article_ID = @id";
            DataTable dt = await SqlHelper.ExecuteTableAsync(sql, new SqlParameter("@id", articleId));
            if (dt.Rows.Count == 0) return null;

            var art = MapArticleRow(dt.Rows[0]);
            art.Attachments = await GetAttachmentsAsync(articleId);
            art.Notes = await GetNotesAsync(articleId);
            return art;
        }

        /// <summary>
        /// 保存或更新手册（新建/编辑闭环，更新前自动生成审计快照，需具备运维编辑权限）
        /// </summary>
        public async Task<int> SaveArticleAsync(KnowledgeArticle article)
        {
            CurrentUser.EnsureCanEdit("保存排障知识库手册");
            await EnsureSchemaAsync();
            article.SyncStepsJson();

            if (article.ArticleId <= 0)
            {
                // 生成手册编号
                if (string.IsNullOrWhiteSpace(article.ArticleCode))
                {
                    article.ArticleCode = $"SOP-{DateTime.Now:yyyyMM}-{Random.Shared.Next(100, 999)}";
                }

                string insertSql = @"
INSERT INTO dbo.IT_Knowledge_Articles (
    Article_Code, Title, Category, Target_Environment, Keywords, Summary, Steps_Json, View_Count, Author, Created_At, Updated_At
) VALUES (
    @code, @title, @cat, @env, @kw, @summary, @steps, 0, @author, GETDATE(), GETDATE()
);
SELECT SCOPE_IDENTITY();";

                var ps = new[]
                {
                    new SqlParameter("@code", article.ArticleCode),
                    new SqlParameter("@title", article.Title),
                    new SqlParameter("@cat", article.Category),
                    new SqlParameter("@env", (object?)article.TargetEnvironment ?? DBNull.Value),
                    new SqlParameter("@kw", (object?)article.Keywords ?? DBNull.Value),
                    new SqlParameter("@summary", (object?)article.Summary ?? DBNull.Value),
                    new SqlParameter("@steps", article.StepsJson),
                    new SqlParameter("@author", string.IsNullOrWhiteSpace(article.Author) ? "系统管理员" : article.Author)
                };

                object? newId = await SqlHelper.ExecuteScalarAsync(insertSql, ps);
                int id = Convert.ToInt32(newId);
                article.ArticleId = id;
                return id;
            }
            else
            {
                // 自动保存修改前的版本快照
                try
                {
                    string oldSql = "SELECT Title, Steps_Json, Author FROM dbo.IT_Knowledge_Articles WHERE Article_ID = @id";
                    DataTable oldDt = await SqlHelper.ExecuteTableAsync(oldSql, new SqlParameter("@id", article.ArticleId));
                    if (oldDt.Rows.Count > 0)
                    {
                        string oldTitle = oldDt.Rows[0]["Title"]?.ToString() ?? "";
                        string oldSteps = oldDt.Rows[0]["Steps_Json"]?.ToString() ?? "[]";
                        string oldAuthor = oldDt.Rows[0]["Author"]?.ToString() ?? "系统管理员";
                        await CreateRevisionSnapshotAsync(article.ArticleId, oldTitle, oldSteps, "编辑前自动快照", oldAuthor);
                    }
                }
                catch (Exception ex)
                {
                    AppLogger.Warn($"保存修订快照跳过: {ex.Message}");
                }

                string updateSql = @"
UPDATE dbo.IT_Knowledge_Articles SET
    Title = @title,
    Category = @cat,
    Target_Environment = @env,
    Keywords = @kw,
    Summary = @summary,
    Steps_Json = @steps,
    Author = @author,
    Updated_At = GETDATE()
WHERE Article_ID = @id";

                var ps = new[]
                {
                    new SqlParameter("@title", article.Title),
                    new SqlParameter("@cat", article.Category),
                    new SqlParameter("@env", (object?)article.TargetEnvironment ?? DBNull.Value),
                    new SqlParameter("@kw", (object?)article.Keywords ?? DBNull.Value),
                    new SqlParameter("@summary", (object?)article.Summary ?? DBNull.Value),
                    new SqlParameter("@steps", article.StepsJson),
                    new SqlParameter("@author", string.IsNullOrWhiteSpace(article.Author) ? "系统管理员" : article.Author),
                    new SqlParameter("@id", article.ArticleId)
                };

                await SqlHelper.ExecuteNonQueryAsync(updateSql, ps);
                return article.ArticleId;
            }
        }

        #region 附件与工具包 (Attachments)
        public async Task<List<KnowledgeAttachmentItem>> GetAttachmentsAsync(int articleId)
        {
            await EnsureSchemaAsync();
            string sql = @"SELECT Attachment_ID, Article_ID, File_Name, File_Size, Uploaded_By, Uploaded_At 
                           FROM dbo.IT_Knowledge_Attachments 
                           WHERE Article_ID = @aid 
                           ORDER BY Attachment_ID ASC";
            DataTable dt = await SqlHelper.ExecuteTableAsync(sql, new SqlParameter("@aid", articleId));
            var list = new List<KnowledgeAttachmentItem>();
            foreach (DataRow row in dt.Rows)
            {
                list.Add(new KnowledgeAttachmentItem
                {
                    AttachmentId = Convert.ToInt32(row["Attachment_ID"]),
                    ArticleId = Convert.ToInt32(row["Article_ID"]),
                    FileName = row["File_Name"]?.ToString() ?? "",
                    FileSize = Convert.ToInt64(row["File_Size"]),
                    UploadedBy = row["Uploaded_By"]?.ToString() ?? "系统管理员",
                    UploadedAt = Convert.ToDateTime(row["Uploaded_At"])
                });
            }
            return list;
        }

        public async Task<int> SaveAttachmentAsync(int articleId, string fileName, byte[] data, string uploadedBy)
        {
            CurrentUser.EnsureCanEdit("上传知识库附件");
            await EnsureSchemaAsync();
            string sql = @"
INSERT INTO dbo.IT_Knowledge_Attachments (Article_ID, File_Name, File_Size, File_Data, Uploaded_By, Uploaded_At)
VALUES (@aid, @name, @size, @data, @by, GETDATE());
SELECT SCOPE_IDENTITY();";
            var ps = new[]
            {
                new SqlParameter("@aid", articleId),
                new SqlParameter("@name", fileName),
                new SqlParameter("@size", (long)data.Length),
                new SqlParameter("@data", SqlDbType.VarBinary, -1) { Value = data },
                new SqlParameter("@by", string.IsNullOrWhiteSpace(uploadedBy) ? "系统管理员" : uploadedBy)
            };
            object? id = await SqlHelper.ExecuteScalarAsync(sql, ps);
            return Convert.ToInt32(id);
        }

        public async Task<(string FileName, byte[] Data)?> GetAttachmentDataAsync(int attachmentId)
        {
            await EnsureSchemaAsync();
            string sql = "SELECT File_Name, File_Data FROM dbo.IT_Knowledge_Attachments WHERE Attachment_ID = @id";
            DataTable dt = await SqlHelper.ExecuteTableAsync(sql, new SqlParameter("@id", attachmentId));
            if (dt.Rows.Count == 0) return null;
            string fileName = dt.Rows[0]["File_Name"]?.ToString() ?? "attachment.dat";
            byte[] data = (byte[])dt.Rows[0]["File_Data"];
            return (fileName, data);
        }

        public async Task<bool> DeleteAttachmentAsync(int attachmentId)
        {
            CurrentUser.EnsureCanEdit("删除知识库附件");
            await EnsureSchemaAsync();
            string sql = "DELETE FROM dbo.IT_Knowledge_Attachments WHERE Attachment_ID = @id";
            int rows = await SqlHelper.ExecuteNonQueryAsync(sql, new SqlParameter("@id", attachmentId));
            return rows > 0;
        }
        #endregion

        #region 一线实战笔记 (Field Notes)
        public async Task<List<KnowledgeNoteItem>> GetNotesAsync(int articleId)
        {
            await EnsureSchemaAsync();
            string sql = @"SELECT Note_ID, Article_ID, Author, Note_Text, Created_At 
                           FROM dbo.IT_Knowledge_Notes 
                           WHERE Article_ID = @aid 
                           ORDER BY Created_At DESC, Note_ID DESC";
            DataTable dt = await SqlHelper.ExecuteTableAsync(sql, new SqlParameter("@aid", articleId));
            var list = new List<KnowledgeNoteItem>();
            foreach (DataRow row in dt.Rows)
            {
                list.Add(new KnowledgeNoteItem
                {
                    NoteId = Convert.ToInt32(row["Note_ID"]),
                    ArticleId = Convert.ToInt32(row["Article_ID"]),
                    Author = row["Author"]?.ToString() ?? "现场工程师",
                    NoteText = row["Note_Text"]?.ToString() ?? "",
                    CreatedAt = Convert.ToDateTime(row["Created_At"])
                });
            }
            return list;
        }

        public async Task<int> AddNoteAsync(int articleId, string author, string noteText)
        {
            CurrentUser.EnsureCanEdit("添加知识库评论笔记");
            await EnsureSchemaAsync();
            string sql = @"
INSERT INTO dbo.IT_Knowledge_Notes (Article_ID, Author, Note_Text, Created_At)
VALUES (@aid, @author, @text, GETDATE());
SELECT SCOPE_IDENTITY();";
            var ps = new[]
            {
                new SqlParameter("@aid", articleId),
                new SqlParameter("@author", string.IsNullOrWhiteSpace(author) ? "现场工程师" : author),
                new SqlParameter("@text", noteText)
            };
            object? id = await SqlHelper.ExecuteScalarAsync(sql, ps);
            return Convert.ToInt32(id);
        }

        public async Task<bool> DeleteNoteAsync(int noteId)
        {
            CurrentUser.EnsureCanEdit("删除知识库评论笔记");
            await EnsureSchemaAsync();
            string sql = "DELETE FROM dbo.IT_Knowledge_Notes WHERE Note_ID = @id";
            int rows = await SqlHelper.ExecuteNonQueryAsync(sql, new SqlParameter("@id", noteId));
            return rows > 0;
        }
        #endregion

        #region 版本修订历史 (Revisions)
        public async Task<List<KnowledgeRevisionItem>> GetRevisionsAsync(int articleId)
        {
            await EnsureSchemaAsync();
            string sql = @"SELECT Revision_ID, Article_ID, Revision_No, Title, Steps_Json, Change_Summary, Modified_By, Modified_At 
                           FROM dbo.IT_Knowledge_Revisions 
                           WHERE Article_ID = @aid 
                           ORDER BY Revision_No DESC";
            DataTable dt = await SqlHelper.ExecuteTableAsync(sql, new SqlParameter("@aid", articleId));
            var list = new List<KnowledgeRevisionItem>();
            foreach (DataRow row in dt.Rows)
            {
                list.Add(new KnowledgeRevisionItem
                {
                    RevisionId = Convert.ToInt32(row["Revision_ID"]),
                    ArticleId = Convert.ToInt32(row["Article_ID"]),
                    RevisionNo = Convert.ToInt32(row["Revision_No"]),
                    Title = row["Title"]?.ToString() ?? "",
                    StepsJson = row["Steps_Json"]?.ToString() ?? "[]",
                    ChangeSummary = row["Change_Summary"]?.ToString() ?? "",
                    ModifiedBy = row["Modified_By"]?.ToString() ?? "系统管理员",
                    ModifiedAt = Convert.ToDateTime(row["Modified_At"])
                });
            }
            return list;
        }

        public async Task<int> CreateRevisionSnapshotAsync(int articleId, string title, string stepsJson, string summary, string modifiedBy)
        {
            CurrentUser.EnsureCanEdit("创建知识库版本快照");
            await EnsureSchemaAsync();
            string sql = @"
DECLARE @nextNo INT;
SELECT @nextNo = ISNULL(MAX(Revision_No), 0) + 1 FROM dbo.IT_Knowledge_Revisions WHERE Article_ID = @aid;

INSERT INTO dbo.IT_Knowledge_Revisions (Article_ID, Revision_No, Title, Steps_Json, Change_Summary, Modified_By, Modified_At)
VALUES (@aid, @nextNo, @title, @steps, @summary, @by, GETDATE());
SELECT SCOPE_IDENTITY();";

            var ps = new[]
            {
                new SqlParameter("@aid", articleId),
                new SqlParameter("@title", title),
                new SqlParameter("@steps", stepsJson),
                new SqlParameter("@summary", (object?)summary ?? DBNull.Value),
                new SqlParameter("@by", string.IsNullOrWhiteSpace(modifiedBy) ? "系统管理员" : modifiedBy)
            };
            object? id = await SqlHelper.ExecuteScalarAsync(sql, ps);
            return Convert.ToInt32(id);
        }

        public async Task<bool> RollbackToRevisionAsync(int articleId, int revisionId, string rollbackAuthor)
        {
            CurrentUser.EnsureCanEdit("回滚知识库历史版本");
            await EnsureSchemaAsync();
            string getSql = "SELECT Title, Steps_Json FROM dbo.IT_Knowledge_Revisions WHERE Revision_ID = @rid AND Article_ID = @aid";
            DataTable dt = await SqlHelper.ExecuteTableAsync(getSql, new SqlParameter("@rid", revisionId), new SqlParameter("@aid", articleId));
            if (dt.Rows.Count == 0) return false;

            string targetTitle = dt.Rows[0]["Title"]?.ToString() ?? "";
            string targetSteps = dt.Rows[0]["Steps_Json"]?.ToString() ?? "[]";

            // 先将当前版本快照保存进修订表
            var current = await GetArticleByIdAsync(articleId);
            if (current != null)
            {
                await CreateRevisionSnapshotAsync(articleId, current.Title, current.StepsJson, $"回滚至修订版本 #{revisionId} 前的备份", rollbackAuthor);
            }

            string updateSql = @"
UPDATE dbo.IT_Knowledge_Articles SET
    Title = @title,
    Steps_Json = @steps,
    Author = @author,
    Updated_At = GETDATE()
WHERE Article_ID = @id";

            var ps = new[]
            {
                new SqlParameter("@title", targetTitle),
                new SqlParameter("@steps", targetSteps),
                new SqlParameter("@author", rollbackAuthor),
                new SqlParameter("@id", articleId)
            };
            int rows = await SqlHelper.ExecuteNonQueryAsync(updateSql, ps);
            return rows > 0;
        }
        #endregion

        /// <summary>
        /// 删除实战手册
        /// </summary>
        public async Task<bool> DeleteArticleAsync(int articleId)
        {
            CurrentUser.EnsureCanEdit("删除知识库文章");
            await EnsureSchemaAsync();
            string sql = "DELETE FROM dbo.IT_Knowledge_Articles WHERE Article_ID = @id";
            int rows = await SqlHelper.ExecuteNonQueryAsync(sql, new SqlParameter("@id", articleId));
            return rows > 0;
        }

        private static KnowledgeArticle MapArticleRow(DataRow r)
        {
            return new KnowledgeArticle
            {
                ArticleId = Convert.ToInt32(r["Article_ID"]),
                ArticleCode = r["Article_Code"]?.ToString() ?? "",
                Title = r["Title"]?.ToString() ?? "",
                Category = r["Category"]?.ToString() ?? "系统部署",
                TargetEnvironment = r["Target_Environment"]?.ToString() ?? "",
                Keywords = r["Keywords"]?.ToString() ?? "",
                Summary = r["Summary"]?.ToString() ?? "",
                StepsJson = r["Steps_Json"]?.ToString() ?? "[]",
                ViewCount = r.Table.Columns.Contains("View_Count") && r["View_Count"] != DBNull.Value ? Convert.ToInt32(r["View_Count"]) : 0,
                Author = r["Author"]?.ToString() ?? "系统管理员",
                CreatedAt = r["Created_At"] != DBNull.Value ? Convert.ToDateTime(r["Created_At"]) : DateTime.Now,
                UpdatedAt = r["Updated_At"] != DBNull.Value ? Convert.ToDateTime(r["Updated_At"]) : DateTime.Now
            };
        }

        /// <summary>
        /// 首次空表自动播种 4 篇典型全球企业级 IT 运维 SOP
        /// </summary>
        private async Task SeedInitialArticlesIfEmptyAsync()
        {
            try
            {
                object? countObj = await SqlHelper.ExecuteScalarAsync("SELECT COUNT(1) FROM dbo.IT_Knowledge_Articles");
                int count = Convert.ToInt32(countObj);
                if (count > 0) return;

                // 1. 打印机 0x0000011b
                var sop1 = new KnowledgeArticle
                {
                    ArticleCode = "SOP-2026-001",
                    Title = "Windows 11 打印机共享 0x0000011b 报错一键修复方案",
                    Category = "工控外设",
                    TargetEnvironment = "Windows 10 / Windows 11 / Server 2022",
                    Keywords = "#打印机 #0x0000011b #RPC #Spooler #注册表",
                    Summary = "微软安全补丁 (KB5005565 等) 修复 Print Spooler 权限提升漏洞后，导致局域网通过主机名或 IP 无法连接共享打印机，弹出 0x0000011b 错误。",
                    Author = "全球IT工程师",
                    Steps = new List<KnowledgeStepItem>
                    {
                        new KnowledgeStepItem
                        {
                            StepNo = 1,
                            Title = "修改主机注册表参数放行 RPC 鉴权",
                            Description = "在连接了打印机的主机（服务端）上，以管理员权限打开命令提示符，执行注册表注入指令，禁用强制 RPC 鉴权级别限制。",
                            Command = "reg add \"HKEY_LOCAL_MACHINE\\System\\CurrentControlSet\\Control\\Print\" /v RpcAuthnLevelPrivacyEnabled /t REG_DWORD /d 0 /f",
                            WarningNotice = "注意：此项必须在连接了打印机的【共享服务端】电脑上执行，仅客户端修改无效！"
                        },
                        new KnowledgeStepItem
                        {
                            StepNo = 2,
                            Title = "重启 Print Spooler 打印机后台服务",
                            Description = "注册表参数写入后，必须重启后台打印服务才能立即加载新配置生效。",
                            Command = "net stop spooler && net start spooler",
                            WarningNotice = "服务重启瞬间可能会将队列中挂起的任务刷新重试。"
                        },
                        new KnowledgeStepItem
                        {
                            StepNo = 3,
                            Title = "客户端重新连接共享打印机",
                            Description = "在客户端电脑按 Win+R 输入 \\\\服务端IP，双击打印机图标重新连接并安装驱动即可顺畅打印。",
                            Command = "control printers",
                            WarningNotice = "若仍提示凭据错误，需在凭据管理器中添加服务端 Windows 凭据。"
                        }
                    }
                };

                // 2. 用友/金蝶财务客户端
                var sop2 = new KnowledgeArticle
                {
                    ArticleCode = "SOP-2026-002",
                    Title = "用友 U8+ / 金蝶财务客户端 DCOM 与 SQL 连接配置指南",
                    Category = "软件安装",
                    TargetEnvironment = "Windows 10 / 11 64位专业版",
                    Keywords = "#财务软件 #用友 #金蝶 #DCOM #ActiveX429 #SQLServer",
                    Summary = "财务新电脑安装用友/金蝶客户端后，登录提示'运行时错误 429'、'ActiveX 部件无法创建对象'或无法连接中间件服务器。",
                    Author = "全球IT工程师",
                    Steps = new List<KnowledgeStepItem>
                    {
                        new KnowledgeStepItem
                        {
                            StepNo = 1,
                            Title = "管理员注册核心 DCOM 与脚本运行库",
                            Description = "以管理员身份打开 CMD，批量重新注册 System32 与 SysWOW64 下的核心动态链接库组件。",
                            Command = "regsvr32 /s scrrun.dll && regsvr32 /s msxml4.dll && regsvr32 /s vbscript.dll",
                            WarningNotice = "必须以管理员权限运行命令提示符，否则会被系统 UAC 默默拦截。"
                        },
                        new KnowledgeStepItem
                        {
                            StepNo = 2,
                            Title = "配置系统 DCOM 默认安全与身份模拟级别",
                            Description = "按 Win+R 输入 dcomcnfg 打开组件服务，导航至 [计算机] -> [我的电脑] 属性，确保默认身份验证级别为'连接'，默认模拟级别为'标识'。",
                            Command = "dcomcnfg",
                            WarningNotice = "切勿将默认验证级别改为'无'，否则会导致其他系统服务报 RPC 安全告警。"
                        },
                        new KnowledgeStepItem
                        {
                            StepNo = 3,
                            Title = "本地 Hosts 强制绑定 ERP 应用服务器主机名",
                            Description = "打开 hosts 文件，添加中间件服务器的内网 IP 与主机名映射，防止跨网段 NetBIOS 广播丢失导致频繁掉线。",
                            Command = "notepad.exe C:\\Windows\\System32\\drivers\\etc\\hosts",
                            WarningNotice = "格式：192.168.10.20  UFDATA-SERVER"
                        }
                    }
                };

                // 3. Dell 服务器 iDRAC 与 RAID5
                var sop3 = new KnowledgeArticle
                {
                    ArticleCode = "SOP-2026-003",
                    Title = "Dell PowerEdge 服务器 iDRAC 远程控制与 RAID5 阵列配置手册",
                    Category = "硬件服务器",
                    TargetEnvironment = "Dell PowerEdge R750 / R650 / PERC H755",
                    Keywords = "#Dell #iDRAC #RAID5 #PERC #服务器 #热备盘",
                    Summary = "机架式服务器物理上架后，通过 iDRAC9 远程控制卡初始化网络、配置 PERC 阵列卡 RAID 5 并划分虚拟磁盘 (Virtual Disk)。",
                    Author = "全球IT工程师",
                    Steps = new List<KnowledgeStepItem>
                    {
                        new KnowledgeStepItem
                        {
                            StepNo = 1,
                            Title = "连接 iDRAC 专用带外管理网口",
                            Description = "将网线插入服务器背板标有扳手标识的专属 iDRAC 网口，出厂默认初始 IP 为 192.168.0.120，电脑网卡配置同网段 192.168.0.100 测试连通。",
                            Command = "ping 192.168.0.120 -t",
                            WarningNotice = "默认用户名 root，初始密码位于机箱正面拉取式白色信息标签卡右侧条码下方。"
                        },
                        new KnowledgeStepItem
                        {
                            StepNo = 2,
                            Title = "创建 PERC RAID 5 虚拟磁盘",
                            Description = "登录 iDRAC Web 控制台，进入 [存储] -> [虚拟磁盘] -> [创建虚拟磁盘]，布局选择 RAID 5，勾选至少 3 块同规格 SAS/SATA 硬盘，条带大小建议 64KB。",
                            Command = "racadm storage get vdisks",
                            WarningNotice = "RAID 5 容量利用率为 (N-1)*单盘容量，创建时需勾选'快速初始化'以提高创建速度。"
                        }
                    }
                };

                // 4. 域控加域失败排查
                var sop4 = new KnowledgeArticle
                {
                    ArticleCode = "SOP-2026-004",
                    Title = "域控加域失败排查与 GPO 组策略强制刷新指引",
                    Category = "系统部署",
                    TargetEnvironment = "Active Directory / Windows 10/11 Enterprise",
                    Keywords = "#ActiveDirectory #加域 #DNS #GPO #0x80070005 #gpupdate",
                    Summary = "终端加入公司 Active Directory 域时提示'找不到网络路径'或'指定的域不存在或无法联系'。",
                    Author = "全球IT工程师",
                    Steps = new List<KnowledgeStepItem>
                    {
                        new KnowledgeStepItem
                        {
                            StepNo = 1,
                            Title = "检查本地网卡首选 DNS 设置",
                            Description = "加域失败 90% 是由于本地网卡首选 DNS 被配成了公网 DNS（如 114.114.114.114 或 8.8.8.8），必须将首选 DNS 设为内网域控服务器 IP。",
                            Command = "ipconfig /all",
                            WarningNotice = "备用 DNS 也不可填写公网 DNS，防止 Windows 查询外网超时引起认证失败。"
                        },
                        new KnowledgeStepItem
                        {
                            StepNo = 2,
                            Title = "验证 Kerberos 与 LDAP SRV 记录解析",
                            Description = "在终端执行 nslookup 查询域控 SRV 记录，确保能够正确解析到域控主机名与 IP 地址。",
                            Command = "nslookup -type=srv _ldap._tcp.dc._msdcs.yourdomain.com",
                            WarningNotice = "若解析超时，需排查终端所在 VLAN 与服务器 VLAN 间的 53/TCP/UDP 端口放行。"
                        },
                        new KnowledgeStepItem
                        {
                            StepNo = 3,
                            Title = "强制刷新 GPO 组策略",
                            Description = "加域成功并重启后，手动执行组策略强制刷新，确保防病毒策略、统一壁纸与安全基线就绪。",
                            Command = "gpupdate /force",
                            WarningNotice = "提示计算机策略刷新成功后，若涉及软件下发可能需要注销或重启一次。"
                        }
                    }
                };

                int id1 = await SaveArticleAsync(sop1);
                await SaveArticleAsync(sop2);
                await SaveArticleAsync(sop3);
                await SaveArticleAsync(sop4);

                // 为 SOP 1 自动注入离线工具附件与一线踩坑笔记
                string regContent = "Windows Registry Editor Version 5.00\r\n\r\n[HKEY_LOCAL_MACHINE\\System\\CurrentControlSet\\Control\\Print]\r\n\"RpcAuthnLevelPrivacyEnabled\"=dword:00000000\r\n";
                byte[] regBytes = System.Text.Encoding.UTF8.GetBytes(regContent);
                if (CurrentUser.CanEditAssets) await SaveAttachmentAsync(id1, "Fix_Print_RpcAuthnLevel_0x0000011b.reg", regBytes, "全球IT工程师");
                if (CurrentUser.CanEditAssets) await AddNoteAsync(id1, "张工 (现场一线运维)", "实测对 Windows 11 22H2/23H2/24H2 共享打印机报错 100% 修复有效。注意：只需在连接物理打印机的服务端电脑执行，客户端电脑无需修改！");
            }
            catch (Exception ex)
            {
                AppLogger.Error("KnowledgeBaseRepository.SeedInitialArticlesIfEmptyAsync", ex);
            }
        }

        #region 兼容历史工单维修记录
        public async Task<DataTable> GetKnowledgeAsync(string keyword)
        {
            await EnsureSchemaAsync();
            string sql = @"
                SELECT 
                    Ticket_ID AS '工单号', 
                    Repair_Date AS '维修日期', 
                    Issue_Category AS '分类', 
                    SW_No AS '关联资产', 
                    Requester AS '报修人', 
                    Symptom AS '故障现象', 
                    Solution AS '解决方案', 
                    Keywords AS '关键字标签',
                    CASE WHEN Is_Resolved = 1 THEN '已解决' ELSE '待跟进' END AS '状态',
                    Handler AS '处理人'
                FROM IT_Troubleshooting_Logs
                WHERE 1=1";

            List<SqlParameter> paramList = new List<SqlParameter>();

            if (!string.IsNullOrEmpty(keyword))
            {
                sql += " AND (Symptom LIKE @key OR Solution LIKE @key OR Keywords LIKE @key OR Issue_Category LIKE @key)";
                paramList.Add(new SqlParameter("@key", "%" + keyword + "%"));
            }

            sql += " ORDER BY Ticket_ID DESC";

            return await SqlHelper.ExecuteTableAsync(sql, paramList.ToArray());
        }

        public async Task<bool> DeleteKnowledgeAsync(string ticketId)
        {
            CurrentUser.EnsureCanEdit("删除知识库条目");
            await EnsureSchemaAsync();
            string deleteSql = "DELETE FROM IT_Troubleshooting_Logs WHERE Ticket_ID = @id";
            int rows = await SqlHelper.ExecuteNonQueryAsync(deleteSql, new SqlParameter("@id", ticketId));
            return rows > 0;
        }
        #endregion
    }
}
