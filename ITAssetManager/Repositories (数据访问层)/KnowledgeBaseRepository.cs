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
FROM dbo.IT_Knowledge_Articles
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
        /// 获取单篇手册完整详情并原子增加阅读次数
        /// </summary>
        public async Task<KnowledgeArticle?> GetArticleByIdAsync(int articleId)
        {
            await EnsureSchemaAsync();

            // 递增浏览计数
            _ = SqlHelper.ExecuteNonQueryAsync(
                "UPDATE dbo.IT_Knowledge_Articles SET View_Count = View_Count + 1 WHERE Article_ID = @id",
                new SqlParameter("@id", articleId));

            string sql = "SELECT * FROM dbo.IT_Knowledge_Articles WHERE Article_ID = @id";
            DataTable dt = await SqlHelper.ExecuteTableAsync(sql, new SqlParameter("@id", articleId));
            if (dt.Rows.Count == 0) return null;

            return MapArticleRow(dt.Rows[0]);
        }

        /// <summary>
        /// 保存或更新手册（新建/编辑闭环）
        /// </summary>
        public async Task<int> SaveArticleAsync(KnowledgeArticle article)
        {
            await EnsureSchemaAsync();
            article.SyncStepsJson();

            if (article.ArticleId <= 0)
            {
                // 生成手册编号
                if (string.IsNullOrWhiteSpace(article.ArticleCode))
                {
                    article.ArticleCode = $"SOP-{DateTime.Now:yyyyMM}-{new Random().Next(100, 999)}";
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

        /// <summary>
        /// 删除实战手册
        /// </summary>
        public async Task<bool> DeleteArticleAsync(int articleId)
        {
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
                            Description = "按 Win+R 输入 dcomcnfg 打开组件服务，导航至 [计算机] ➔ [我的电脑] 属性，确保默认身份验证级别为'连接'，默认模拟级别为'标识'。",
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
                            Description = "登录 iDRAC Web 控制台，进入 [存储] ➔ [虚拟磁盘] ➔ [创建虚拟磁盘]，布局选择 RAID 5，勾选至少 3 块同规格 SAS/SATA 硬盘，条带大小建议 64KB。",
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

                await SaveArticleAsync(sop1);
                await SaveArticleAsync(sop2);
                await SaveArticleAsync(sop3);
                await SaveArticleAsync(sop4);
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
            await EnsureSchemaAsync();
            string deleteSql = "DELETE FROM IT_Troubleshooting_Logs WHERE Ticket_ID = @id";
            int rows = await SqlHelper.ExecuteNonQueryAsync(deleteSql, new SqlParameter("@id", ticketId));
            return rows > 0;
        }
        #endregion
    }
}
