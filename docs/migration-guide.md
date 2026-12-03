# ITAssetManager 迁移操作指南（个人设备 → 公司设备）

> 场景：把整套 IT 资产管理系统（WPF 程序 + ITAssetDb 数据库的全部数据）
> 从个人电脑完整搬到公司电脑，数据一条不丢。
>
> 本机现状（迁移起点）：
> - 程序：`E:\ITAssetManager 修炼版\release\Wpf`（自包含发布，**目标机无需装 .NET**）
> - 数据库：SQL Server **2022**（版本号 16.x），库名 `ITAssetDb`
> - 数据备份：`E:\ITAssetManager 修炼版\ITAssetDb_Backups\ITAssetDb_20260813_145237.bak`（迁移前最新备份）

---

## 总览：迁移五步

```
① 个人设备打包迁移文件  →  ② 公司设备安装 SQL Server 2022
③ 还原数据库(.bak)      →  ④ 放置程序并核对连接串  →  ⑤ 启动验证 + 设置自动备份
```

| 步骤 | 在哪台设备 | 大约耗时 |
|---|---|---|
| ① 打包迁移文件 | 个人设备 | 5 分钟 |
| ② 安装 SQL Server 2022 | 公司设备 | 15~30 分钟 |
| ③ 还原数据库 | 公司设备 | 5 分钟 |
| ④ 放置程序 + 连接串 | 公司设备 | 2 分钟 |
| ⑤ 验证 + 定时备份 | 公司设备 | 5 分钟 |

---

## ① 个人设备：打包迁移文件

### 1.1 生成最新数据库备份（重要：搬数据靠它）

```powershell
powershell -ExecutionPolicy Bypass -File "E:\ITAssetManager 修炼版\database\backup-itassetdb.ps1" -BackupDir "E:\ITAssetManager 修炼版\ITAssetDb_Backups"
```

看到 `BACKUP_OK: ...\ITAssetDb_yyyyMMdd_HHmmss.bak` 即成功。
（已于迁移准备阶段生成过一份：`ITAssetDb_20260813_145237.bak`，正式搬迁当天建议再跑一次拿最新的。）

### 1.2 打包以下三样东西

| # | 内容 | 路径 | 说明 |
|---|---|---|---|
| 1 | **程序发布目录（整个文件夹）** | `E:\ITAssetManager 修炼版\release\Wpf` | 自包含发布，含运行库，目标机不用装 .NET |
| 2 | **数据库备份文件** | `ITAssetDb_Backups\` 下**最新的那个 .bak** | 全部业务数据都在里面 |
| 3 | **建库脚本（保险起见）** | `database\ITAssetDb_init.sql` | 程序已内嵌此脚本，此份仅作应急备用 |

建议压缩成一个 zip（如 `ITAssetManager_迁移包.zip`）通过 U 盘/公司认可的方式拷贝。

> ⚠️ 注意：`release\Wpf\DbConnStr.local.txt` 里含 sa 明文密码，
> 拷贝介质（U盘等）注意保管；到公司后如公司要求使用不同密码，见步骤 ④。

---

## ② 公司设备：安装 SQL Server 2022

### 2.1 需要安装的软件清单

| 软件 | 是否必须 | 用途 |
|---|---|---|
| **SQL Server 2022**（Express 免费版即可） | ✅ 必须 | 存数据库；**版本必须 ≥ 2022**，低版本（2019/2017）无法还原 2022 的 .bak |
| **SSMS**（SQL Server Management Studio） | 强烈建议 | 还原数据库、日常查库排错 |
| .NET 运行时 | ❌ 不需要 | 程序是自包含发布，已内置运行库 |
| Visual Studio | ❌ 不需要 | 只运行程序不需要开发环境 |

下载地址（微软官方免费）：
- SQL Server 2022 Express：https://www.microsoft.com/sql-server/sql-server-downloads （选 Express 免费版）
- SSMS：https://learn.microsoft.com/sql/ssms/download-sql-server-management-studio-ssms

> 如果公司设备已有 SQL Server：用 SSMS 执行 `SELECT @@VERSION` 查看版本，
> 只要是 2022 或更高即可直接跳到步骤 ③；低于 2022 则无法还原，需另装 2022 实例。

### 2.2 安装要点（照着选，避免踩坑）

1. **安装类型**：选"基本(Basic)"即可，或自定义。
2. **实例**：装**默认实例**（实例名 `MSSQLSERVER`）最省事，与连接串 `Server=127.0.0.1` 直接匹配。
3. **身份验证模式**：选**混合模式（SQL Server 和 Windows 身份验证）**。
4. **sa 密码**：设置 sa 账号密码。
   - 想省事：设成与原来一致 `shangxiN3043`，连接串一个字都不用改；
   - 想更安全：设公司要求的新密码，之后按步骤 ④ 改 `DbConnStr.local.txt` 即可。
5. 装完后确认服务已启动：`Win+R` 输入 `services.msc`，找到 **SQL Server (MSSQLSERVER)**，状态应为"正在运行"。

### 2.3 公司设备常见拦路虎：1433 端口被 Hyper-V 占用

公司电脑常开 Hyper-V / WSL2，会占用 1433 端口导致 SQL Server 服务起不来。
装完先验证一下：

```powershell
Test-NetConnection -ComputerName 127.0.0.1 -Port 1433
```

- `TcpTestSucceeded : True` → 端口正常，继续步骤 ③。
- `False` 且 SQL Server 服务启动失败 → 执行
  `netsh int ipv4 show excludedportrange protocol=tcp` 查看排除范围，
  在 SQL Server 配置管理器里给 SQL Server 换一个排除范围外的静态端口（如 14330），
  之后连接串写 `Server=127.0.0.1,14330`。详见 `docs\port-1433-troubleshooting.md`。

---

## ③ 公司设备：还原数据库

把迁移包解压后，将最新的 `.bak` 放到一个本地路径（例如 `C:\ITAssetDb_Backups\`）。

### 方式 A：SSMS 图形界面（推荐）

1. 打开 SSMS，用 Windows 身份验证或 sa 登录本机 SQL Server。
2. 左侧"数据库"节点 → 右键 → **还原数据库**。
3. 来源选**设备** → 点 `...` → 添加 → 选中拷贝过来的 `.bak` 文件 → 确定。
4. "目标"处数据库名保持 `ITAssetDb` → 确定，等待还原完成。

### 方式 B：SQL 命令

在 SSMS 查询窗口执行（路径改成实际 .bak 路径）：

```sql
RESTORE DATABASE [ITAssetDb]
FROM DISK = N'C:\ITAssetDb_Backups\ITAssetDb_20260813_145237.bak'
WITH REPLACE;
```

> ⚠️ 不要直接运行 `ITAssetDb_init.sql` 建空库来"代替"还原——
> 那是空库脚本，只在你不需要旧数据时才用；迁移必须走 .bak 还原。

---

## ④ 公司设备：放置程序 + 核对连接串

1. 把 `release\Wpf` **整个文件夹**拷到公司电脑任意位置（如 `D:\ITAssetManager\Wpf`），
   建议**不要**放在 C 盘需要管理员权限的目录（如 `Program Files`）。
2. 确认文件夹里有 `DbConnStr.local.txt`（随发布目录一起拷过来的）。
3. 用记事本打开 `DbConnStr.local.txt` 核对：

```
Server=127.0.0.1;Database=ITAssetDb;User Id=sa;Password=shangxiN3043;TrustServerCertificate=True;
```

按需修改：

| 情况 | 改法 |
|---|---|
| sa 密码与原机一致 | 不用改 |
| sa 用了新密码 | 只改 `Password=` 后的内容 |
| SQL Server 用了非 1433 端口（见 2.3） | `Server=127.0.0.1,14330`（换成实际端口） |
| 装的是命名实例（非默认实例） | `Server=127.0.0.1\实例名` |

---

## ⑤ 启动验证 + 设置自动备份

### 5.1 启动验证

1. 双击 `ITAssetManager.Wpf.exe` 启动。
2. **不应出现**"数据库初始化失败"弹窗（出现则按文末排查）。
3. 登录：使用原系统的账号密码（数据已从 .bak 还原，**不是**初始的 admin/12345678；
   若还原的是空库才是默认账号 `admin / 12345678`）。
4. 抽查数据：资产列表条数、工单、知识库是否与个人设备一致。

也可用命令行单独验证数据库连通（退出码 0 = 成功）：

```powershell
& "D:\ITAssetManager\Wpf\ITAssetManager.Wpf.exe" --init-db
```

### 5.2 设置每日自动备份（强烈建议）

把 `database\backup-itassetdb.ps1` 也拷到公司电脑（如 `D:\ITAssetManager\database\`），注册定时任务：

```bat
schtasks /Create /TN "ITAssetDbBackup" /SC DAILY /ST 02:00 /RU SYSTEM /F ^
  /TR "powershell -ExecutionPolicy Bypass -File \"D:\ITAssetManager\database\backup-itassetdb.ps1\" -BackupDir \"D:\ITAssetManager\backups\""
```

> sa 用了新密码或非 1433 端口时，在 `/TR` 末尾追加
> `-ConnectionString "Server=127.0.0.1;Database=ITAssetDb;User Id=sa;Password=新密码;TrustServerCertificate=True;"`。

验证任务：`schtasks /Query /TN "ITAssetDbBackup"`；手动试跑一次确认生成 .bak。

---

## 附：后续本地加了表/列，如何同步到公司电脑（不丢公司数据）

**不要再靠备份/还原来同步结构**——还原是整库覆盖，会把公司电脑里新录入的数据冲掉。
程序已内置“启动时自动结构升级”：内嵌的 `ITAssetDb_init.sql` 每次启动都会幂等重跑，
缺失的表/列/种子自动补建，已有数据原封不动。正确流程：

1. **本地开发时**：新增表/列/种子一律写进 `database\ITAssetDb_init.sql`，且必须带存在性防护：

   ```sql
   -- 新增表
   IF OBJECT_ID(N'dbo.My_New_Table') IS NULL
   BEGIN
       CREATE TABLE dbo.My_New_Table ( ... );
   END
   GO

   -- 已有表新增列
   IF COL_LENGTH(N'dbo.Assets_Master', N'My_New_Column') IS NULL
   BEGIN
       ALTER TABLE dbo.Assets_Master ADD My_New_Column NVARCHAR(50) NULL;
   END
   GO
   ```

2. **发布新版程序**（`dotnet publish`，脚本会内嵌进 exe 同包）。
3. **公司电脑**：把新版 `release\Wpf` 覆盖拷过去，双击启动——
   程序启动时自动补齐新表/新列，公司已有数据一条不丢。
4. **备份/还原（.bak）只用于“搬数据”**：例如想把家里的台账数据整体带到公司，
   或灾难恢复；要理解它是整库覆盖语义，还原前先确认目标库数据不再需要或已另行备份。

> 两台电脑数据想“合并”（家里录的 + 公司录的都在）没有内置一键方案：
> 选一台为主库，另一台导出 CSV/Excel 后用程序内「批量导入」合入，避免整库覆盖。

---

## 附：常见报错排查

| 现象 | 原因 | 解决 |
|---|---|---|
| 启动弹"数据库初始化失败" | SQL Server 服务没启动 / sa 密码不对 / 端口不对 | 确认服务 `SQL Server (MSSQLSERVER)` 正在运行；核对 `DbConnStr.local.txt` |
| 登录时报无法连接（error 40） | 连接串 Server 写法与实例不匹配 | 按步骤 ④ 表格核对写法 |
| 还原时报"数据库版本 928 高于本机 9xx" | 公司 SQL Server 版本低于 2022 | 升级到 SQL Server 2022 或更高 |
| SQL Server 服务起不来，报端口占用 | 1433 被 Hyper-V 排除范围占用 | 见步骤 2.3，换静态端口 |
| 程序能启动但数据是空的 | 误用了 init 脚本建空库而没还原 .bak | 重新执行步骤 ③ 还原备份 |

## 附：迁移清单（打勾用）

- [ ] 个人设备：跑备份脚本生成最新 .bak
- [ ] 打包：release\Wpf 文件夹 + 最新 .bak（+ init.sql 备用）
- [ ] 公司设备：安装 SQL Server 2022（混合验证、设 sa 密码）+ SSMS
- [ ] 公司设备：1433 端口验证通过
- [ ] 公司设备：还原 .bak 为 ITAssetDb
- [ ] 公司设备：放置程序文件夹、核对 DbConnStr.local.txt
- [ ] 启动无报错、登录成功、数据抽查一致
- [ ] 注册每日自动备份定时任务
