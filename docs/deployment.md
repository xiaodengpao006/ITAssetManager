# ITAssetManager 部署说明

> 适用：把 IT 资产管理系统部署到新机器（每台机器本机运行 SQL Server + 本程序）。

## 1. 新机器部署步骤（全新安装）

1. **安装 SQL Server**（任意版本，推荐 SQL Server Express）
   - 安装为**默认实例**（实例名为 `MSSQLSERVER`），或使用其他实例名并在连接串中写明实例名
   - 启用 TCP/IP（默认即可），确保 **1433 端口**可被本机访问
   - 配置 `sa` 账号密码（与连接串一致），开启"混合身份验证模式"
2. **拷贝程序**：把 `ITAssetManager` 发布目录（`bin\Release\net10.0-windows\` 或发布产物）整体拷到目标机器
3. **配置连接串**（二选一，见下节）
4. **首次运行**：直接双击运行程序，**自动完成建库建表**（创建 `ITAssetDb` 数据库、9 张业务表、索引、种子数据、默认管理员 `admin / 12345678`），无需手工执行 SQL
5. **登录**：`admin / 12345678`（登录后建议在"用户管理"中修改密码）

> 首次建库也可用命令行方式（便于部署脚本）：
> ```bash
> ITAssetManager.exe --init-db
> # 退出码 0 = 成功，1 = 失败
> ```

## 1.1 忘记密码怎么办

系统密码采用 PBKDF2 加盐哈希存储，**无法找回明文**，只能重置：

- **还能登录任一管理员账号**：登录后在「用户管理」中选中目标用户 → 「重置密码」，系统生成随机临时密码并弹窗显示。
- **管理员全部无法登录（锁死）**：出于安全考虑，程序**不提供**免登录的命令行重置入口；
  请用 SSMS 连到 `ITAssetDb`，直接把管理员密码临时改回明文（登录校验兼容旧明文，且登录成功后会自动升级为哈希）：

  ```sql
  UPDATE Users SET Password = 'Temp@123456' WHERE Username = 'admin';
  ```

  随后用 `admin / Temp@123456` 登录，并尽快在「修改密码」中改为新密码。
  > 该语句需要数据库 SA 或 db_owner 权限才能执行，等价于把“自救门槛”交给数据库账号体系。

## 2. 连接串配置

连接串解析优先级（`SqlHelper` 启动时读取）：

### 方式 A（可选，默认关闭）：外部覆盖文件 `DbConnStr.local.txt`

> **从 2026-08 起默认关闭**：为避免连接串明文落盘，程序不再自动读取该文件。
> 需要用到时，先改 `App.config` 中 `appSettings` 的 `AllowLocalPlaintextConnStr` 为 `true`，
> 再在**程序目录**（exe 所在目录）新建文本文件 `DbConnStr.local.txt`，内容为明文连接串一行：

```
Server=127.0.0.1;Database=ITAssetDb;User Id=sa;Password=你的密码;TrustServerCertificate=True;
```

- 开启开关且存在该文件时优先使用，**无需改 App.config 加密连接串**
- 每台设备可放各自的内容（如连本机用 `127.0.0.1`，连中心服务器用 `Server=192.168.x.x`）
- 删除该文件或把开关设回 `false`，即恢复使用 App.config 中的加密连接串

> 安全提醒：`DbConnStr.local.txt` 是明文，密码会落在磁盘上；如对安全要求高，
> 可改用 SQL Server 的 Windows 集成认证（`Integrated Security=True`）从源头免掉落盘密码。

### 方式 B：App.config（内置，AES 加密）

默认使用 `ITAssetManager\Core (核心层)\App.config` 中 AES 加密的 `DbConnStr` 连接串。
如需修改，用与 `CryptoHelper.cs` 相同的密钥重新加密，或直接用方式 A 覆盖。

### 连接串常见写法

| 场景 | 连接串 Server 部分 |
|---|---|
| 本机默认实例（最常用） | `Server=127.0.0.1` |
| 本机命名实例 | `Server=127.0.0.1\MSSQLSERVER1` |
| 本机端口被占用/排除（显式指定端口） | `Server=127.0.0.1,14330` |
| 远程服务器默认实例 | `Server=192.168.1.10` |
| 远程服务器命名实例 + 端口 | `Server=tcp:192.168.1.10,1433` |

> **端口说明**：`Server=127.0.0.1`（不带端口）默认走 1433 端口。若 1433 被占用
> 或落在 Windows 排除端口范围内（常见于启用 Hyper-V 的机器），SQL Server 将无法绑定 1433、
> 服务无法启动。此时给 SQL Server 配置一个排除范围外的静态端口（如 14330），
> 并用 `DbConnStr.local.txt` 覆盖文件连接 `Server=127.0.0.1,14330` 即可，其他机器不受影响。

## 3. 数据库结构说明

- 建库脚本：`database/ITAssetDb_init.sql`（幂等，可重复执行；应用启动时自动执行）
- 数据库名：`ITAssetDb`，排序规则 `Chinese_PRC_CI_AS`
- 应用内置自动迁移（老库升级）：启动时自动补齐 `Assets_Master` 缺失列、建 `Assets_Software` / `Asset_Dict` 并补种子

## 4. 自动备份

### 手动备份

```powershell
powershell -ExecutionPolicy Bypass -File database\backup-itassetdb.ps1
```

连接串解析优先级（与应用程序一致）：
1. `-ConnectionString` 参数（显式指定，最高优先级）
2. 脚本同目录下的 `DbConnStr.local.txt`（明文覆盖）
3. 由 `-Server` / `-Database` / `-Username` / `-Password` 拼接

参数说明：

| 参数 | 默认值 | 说明 |
|---|---|---|
| `-ConnectionString` | 空 | 完整连接串（如 `Server=127.0.0.1,14330;Database=ITAssetDb;User Id=sa;Password=xxx;TrustServerCertificate=True;`） |
| `-Server` | `127.0.0.1` | SQL Server 地址 |
| `-Database` | `ITAssetDb` | 库名 |
| `-Username` / `-Password` | `sa` / 应用同款 | 登录账号 |
| `-BackupDir` | `C:\ITAssetDb_Backups` | 备份目录（自动创建） |
| `-RetainCount` | `14` | 保留最近 N 份，超出的自动删除 |

备份文件命名：`ITAssetDb_20260812_224127.bak`（日期_时间）。

### 注册 Windows 定时任务（每天 02:00 自动备份）

默认实例 / 1433 端口可用时：

```bat
schtasks /Create /TN "ITAssetDbBackup" /SC DAILY /ST 02:00 /F ^
  /TR "powershell -ExecutionPolicy Bypass -File \"C:\ITAssetManager\database\backup-itassetdb.ps1\""
```

本机 SQL Server 使用非 1433 端口（如 14330）时，在命令里带上连接串：

```bat
schtasks /Create /TN "ITAssetDbBackup" /SC DAILY /ST 02:00 /F ^
  /TR "powershell -ExecutionPolicy Bypass -File \"C:\ITAssetManager\database\backup-itassetdb.ps1\" -ConnectionString \"Server=127.0.0.1,14330;Database=ITAssetDb;User Id=sa;Password=你的密码;TrustServerCertificate=True;\""
```

> 注意：`/TR` 里的路径要改为实际部署路径；`schtasks` 默认以当前用户身份运行，
> 建议改用 `/RU SYSTEM` 或以有权限的账号运行，避免密码过期导致任务失效：
> ```bat
> schtasks /Create /TN "ITAssetDbBackup" /SC DAILY /ST 02:00 /RU SYSTEM /F ^
>   /TR "powershell -ExecutionPolicy Bypass -File \"C:\ITAssetManager\database\backup-itassetdb.ps1\""
> ```

查看/删除任务：

```bat
schtasks /Query /TN "ITAssetDbBackup"
schtasks /Delete /TN "ITAssetDbBackup" /F
```

### 恢复备份

在 SQL Server Management Studio 中：**数据库 → 右键 → 还原数据库 → 设备 → 选择 .bak 文件**，
或使用命令：

```sql
RESTORE DATABASE [ITAssetDb] FROM DISK = N'C:\ITAssetDb_Backups\ITAssetDb_20260812_224127.bak' WITH REPLACE;
```

## 4.x 服务端无头巡检调度（DiscoverySchedule）

`ITAssetManager.Server` 内置 `ScheduledDiscoveryHostedService` 后台守护进程，按计划自动执行全网静默发现与对账。
调度参数在服务端 `appsettings.json` 的 `DiscoverySchedule` 节配置：

```json
"DiscoverySchedule": {
  "Cron": "0 2 * * *",
  "Subnets": "",
  "BatchSize": 128,
  "Concurrency": 8
}
```

| 键 | 默认 | 说明 |
|---|---|---|
| `Cron` | `0 2 * * *` | 标准 5 段 Cron（分 时 日 月 周），默认每天 02:00 业务低峰；留空或非法则回退为每 6 小时 |
| `Subnets` | 空 | 额外扫描网段（CIDR，逗号/分号分隔），用于发现存量库之外的影子资产；空则仅扫台账已有 IP |
| `BatchSize` | 128 | 单批探测主机上限（防洪） |
| `Concurrency` | 8 | 并发探测数（1~64） |

巡检结果会自动落库：探测成功刷新资产网络心跳并触发状态机联动；连续离线生成失联预警；硬件私拆漂移生成高危核查工单。
可调用服务端 `GET /api/discovery/status` 查看当前生效计划与上次执行摘要，`POST /api/discovery/trigger` 手动触发一次。

## 5. 常见问题

| 现象 | 原因 | 解决 |
|---|---|---|
| 登录提示无法连接 SQL Server（error 40） | 连接串指向的实例/端口不对 | 按上表核对 Server 写法；本机用 `127.0.0.1` 需 SQL Server 为默认实例且监听 1433 |
| 启动提示"数据库初始化失败" | SQL Server 未启动 / 账号密码错 | 确认服务 `MSSQLSERVER`（或 `MSSQL$实例名`）已启动，连接串正确 |
| SQL Server 服务无法启动，错误日志报 "Tcp port is already in use" / "访问套接字被拒绝" | 端口 1433 被占用或落在 Windows 排除端口范围（常见于启用 Hyper-V 的机器） | `netsh int ipv4 show excludedportrange protocol=tcp` 查看排除范围；换一个排除范围外的静态端口（如 14330），连接串用 `Server=127.0.0.1,14330`；不要尝试把命名实例数据迁到默认实例——默认实例同样绑定 1433，会被同一问题挡住 |
| 多台设备连不上同一数据库 | `127.0.0.1` 是本机回环地址 | 每台设备各自装 SQL Server 并建库，或用 `DbConnStr.local.txt` 指向中心服务器 |
