# SQL Server 1433 端口无法绑定排查记录（Hyper-V 端口排除）

> 适用场景：SQL Server 服务启动失败，错误日志报 "Tcp port is already in use" /
> "访问套接字被拒绝"，换端口或换实例后问题依旧。本文档基于 2026-08-12 本机
> 实际排查过程整理，供其他设备照做参考。

## 1. 现象

- SQL Server 服务启动后立即停止
- `ERRORLOG` 出现以下错误序列：
  ```
  Error: 26023, Severity: 16  →  Server TCP provider failed to listen on [ 'any' <ipv6> 1433]. Tcp port is already in use.
  Error: 17182, Severity: 16  →  TDSSNIClient initialization failed ... 访问套接字被拒绝
  Error: 17826, Severity: 18  →  Could not start the network library
  Error: 17120, Severity: 16  →  SQL Server could not spawn FRunCommunicationsManager thread
  ```
- 事件查看器（系统日志 → Service Control Manager）出现 **7024** 事件，错误为
  "以一种访问权限不允许的方式做了一个访问套接字的尝试"

## 2. 排查步骤（按顺序）

### 2.1 查服务状态
```powershell
Get-Service -Name 'MSSQL*'
```

### 2.2 查端口是否被进程监听
```bat
netstat -ano | findstr 1433
```
> 如果这里查不到任何监听，**不要**断定端口空闲——继续 2.3，这往往正是坑所在。

### 2.3 ★ 关键：查 Windows 排除端口范围
```bat
netsh int ipv4 show excludedportrange protocol=tcp
```
本机排查结果（1433 落在 1392–1591 内）：
```
开始端口    结束端口
1073        1172
1173        1272
1392        1491   ← 1433 在这段
1492        1591   ← 1433 在这段
1592        1691
1718        1817
5357        5357
12085       12184
50000       50059  *   ← * 表示受管理的排除（Hyper-V/WinNAT）
```
**要点**：`Get-NetTCPConnection -LocalPort 1433` 查不到任何连接，但端口仍然无法
绑定——排除范围不是 TCP 连接，常规端口占用检查根本发现不了它。必须用 netsh。

### 2.4 查 ERRORLOG（需要管理员权限）
```
C:\Program Files\Microsoft SQL Server\MSSQL17.<实例注册名>\MSSQL\Log\ERRORLOG
```
> 实例注册名查注册表：`HKLM\SOFTWARE\Microsoft\Microsoft SQL Server\Instance Names\SQL`
> （例如 MSSQLSERVER1 → MSSQL17.MSSQLSERVER1）

### 2.5 查事件日志
```powershell
Get-WinEvent -FilterHashtable @{ LogName='System'; ProviderName='Service Control Manager'; StartTime=(Get-Date).AddHours(-2) }
```

## 3. 原因分析

- 排除范围由 **Hyper-V 网络栈**保留（`vmms` / `vmcompute` / `hns` / `winnat` 服务运行中）
- 本机排除段的典型特征：从 1024 起按 100 端口一段的连续块 → 基本可以断定是 Hyper-V
- `netsh int ipv4 delete excludedportrange` 直接删除会报 **拒绝访问**——范围被运行中的服务占用，无法删除
- 停掉 Hyper-V 网络服务释放端口不现实：会中断虚拟网络，且服务重启/机器重启后排除范围**会恢复**

## 4. 选端口原则

换一个静态端口（推荐做法），按以下顺序筛选：

1. **避开 netsh 排除范围**（最重要）
2. **避开已有监听端口**：`netstat -ano` 确认无进程占用
3. **避开常用端口**：1433（SQL 默认）、1434（SQL Browser）、80/443、3306、5432 等
4. 建议选 **14330**（好记、贴近 SQL 默认值、不在常见排除段）
5. 备选思路：动态端口区 49152–65535 内的端口，但确认不在排除范围

## 5. 修复步骤

### 方式 A（推荐）：SQL Server 配置管理器（图形界面）
1. 打开 SQL Server Configuration Manager
2. SQL Server 网络配置 → `<实例名> 的协议` → TCP/IP → 右键属性
3. IP 地址选项卡 → IPAll → **TCP 端口** 填 `14330`，**TCP 动态端口** 清空
4. 重启 SQL Server 服务（右键服务 → 重新启动，或 `net stop` / `net start`）

### 方式 B：注册表（管理员）
```powershell
# 先备份
reg export "HKLM\SOFTWARE\Microsoft\Microsoft SQL Server\MSSQL17.MSSQLSERVER1\MSSQLServer\SuperSocketNetLib\Tcp\IPAll" ipall-backup.reg /y

# 修改（路径按实际实例注册名调整）
$ipAll = 'HKLM:\SOFTWARE\Microsoft\Microsoft SQL Server\MSSQL17.MSSQLSERVER1\MSSQLServer\SuperSocketNetLib\Tcp\IPAll'
Set-ItemProperty -Path $ipAll -Name 'TcpPort' -Value '14330'
Set-ItemProperty -Path $ipAll -Name 'TcpDynamicPorts' -Value ''

# 重启服务
Restart-Service -Name 'MSSQL$MSSQLSERVER1'
```
> ⚠️ 不要用 `Restart-Service -Force`——它会连带重启 PolyBase 等依赖服务，
> 依赖服务启动失败会导致主服务也起不来（本机就踩过这个坑）。

### 验证
```powershell
Get-NetTCPConnection -LocalPort 14330 -State Listen
# 测试连接
powershell -Command "Add-Type -AssemblyName System.Data; $c=[System.Data.SqlClient.SqlConnection]::new('Server=127.0.0.1,14330;Database=ITAssetDb;User Id=sa;Password=xxx;TrustServerCertificate=True;'); $c.Open(); Write-Output 'OK'"
```

## 6. 注意事项与教训

1. **不要试图迁移数据到默认实例来"解决"**：默认实例同样配置 1433，被同一排除段挡住，
   换汤不换药。真正的问题是端口，不是实例名。
2. 排除范围在重启后可能恢复，若 SQL 服务开机自启且端口被重新排除，会再次启动失败。
3. 端口改完后，应用连接串要跟着改（本机用 `DbConnStr.local.txt` 覆盖文件配
   `Server=127.0.0.1,14330`，其他设备保持 `Server=127.0.0.1`，互不影响）。
4. `Server=127.0.0.1` 不带端口时固定走 1433，没有任何方式让它走别的端口——
   端口被排除的机器只能显式写端口或用命名实例。

## 7. 常用命令速查

| 目的 | 命令 |
|---|---|
| 查排除范围 | `netsh int ipv4 show excludedportrange protocol=tcp` |
| 查端口监听 | `netstat -ano \| findstr 1433` |
| 查服务 | `Get-Service -Name 'MSSQL*'` |
| 查实例注册名 | 注册表 `HKLM\...\Instance Names\SQL` |
| 查 SQL 错误日志 | `Get-Content "C:\Program Files\Microsoft SQL Server\MSSQL17.<实例>\MSSQL\Log\ERRORLOG" -Tail 40` |
| 备份注册表 | `reg export "HKLM:\...\IPAll" backup.reg /y` |
