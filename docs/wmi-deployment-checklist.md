# 资产收集（WMI 远程采集）部署前置条件与排查指南

> 适用:资产自动收集窗口(AssetDiscoveryWindow)通过 WMI 远程读取目标 Windows 电脑的硬件/系统/软件。
> 一句话结论:**目标机需在线 + 开放 WMI/RPC 端口 + 当前账号(或所填域账号)对目标机有管理员权限**,三者缺一即采集失败。
> 排查入口:界面上「IconEye 连通性预检」为**四探针分离预检**(Ping → TCP 135 → WMI 连接 → WMI 查询权限),
> 先跑一遍预检即可定位失败环节(离线?防火墙拦 135?凭据被拒?权限不足?),再按本文档逐项排查。

---

## 1. 目标机前置条件

| 条件 | 要求 | 说明 |
|---|---|---|
| 系统 | Windows 10/11 Pro 及以上,或 Windows Server | Home 版缺少部分 WMI 组件/远程能力 |
| 在线 | 目标机网络可达(可 ping 通) | 离线必然失败 |
| 服务 | `Windows Management Instrumentation`(Winmgmt)已启动 | 默认自动,被禁用需修复 |
| 服务 | `Remote Registry` 已启动(可选) | 仅采集"软件清单"需要;失败自动回退 WMI 方式,不影响其他数据 |
| 凭据 | 采集账号在目标机 **Administrators 组** | 无管理员权限 → 0x80070005 |

## 2. 端口与防火墙

| 用途 | 端口 | 协议 |
|---|---|---|
| WMI/DCOM 初始连接 | **135** (RPC Endpoint Mapper) | TCP |
| 远程注册表 / SMB | **445** | TCP |
| DCOM 动态端口 | **49152–65535**(默认范围) | TCP |
| ICMP | (可选) | 便于 ping 探测 |

**防火墙放行方式(三选一,推荐 GPO):**

1. **GPO(推荐,域环境)**:计算机配置 → 管理模板 → 网络 → 网络连接 → Windows 防火墙 → 入站规则,放行内置规则:
   - `Windows Management Instrumentation (WMI-In)`
   - `Remote Event Log Management`(可选)
   - 或运行 `wf.msc` 为"Windows 管理规范(WMI)"新建入站规则,端口 135 + 动态高端口范围。
2. **单机命令**(管理员 PowerShell,临时验证用):
   ```powershell
   netsh advfirewall firewall set rule group="Windows Management Instrumentation (WMI)" new enable=yes
   netsh advfirewall firewall set rule group="远程服务管理" new enable=yes
   ```
3. 关闭防火墙(仅测试环境,不推荐生产)。

## 3. 凭据要求

- **当前 Windows 凭据模式**:要求本机与目标机同域,且本机账号在目标机 Administrators 组。
- **指定账号模式(域账号 / 本地账号)**:勾选"指定账号(域 / 本地)",填 域+账号+密码 或 本地账号+密码。
  - **域账号**:填 域 + 账号 + 密码,该账号需在目标机 Administrators 组。
  - **本地(非域)账号**:把"域"**留空**即可,账号填目标机的本地管理员账号(如 Administrator)。非域(工作组)机器的采集走此方式。
- **测试连接按钮**:正式采集前可点 `IconPlug 测试连接`,用当前凭据对列表第一台机器做轻量 WMI 建连,失败时给出定位提示(本地账号会提示检查 LocalAccountTokenFilterPolicy)。
- **本地管理员账号(非域)踩坑**:Windows 的 UAC 远程限制会过滤本地管理员令牌。若用本地账号(如目标机的 Administrator)远程采集,需在目标机注册表设置:
  ```
  HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System
  → LocalAccountTokenFilterPolicy = 1 (DWORD)
  ```
  改后需重启目标机生效。域账号通常不受此限制。

## 4. 快速验证命令(在采集机执行)

```powershell
# 1) 先看目标机通不通
ping 目标机

# 2) 经典 wmic 测试(旧工具,仍可用于验证)
wmic /node:目标机 /user:域\账号 /password:*** path win32_computersystem get name,model

# 3) 现代 PowerShell 测试
Get-CimInstance -ComputerName 目标机 -ClassName Win32_OperatingSystem
Get-WmiObject -ComputerName 目标机 -Class Win32_BIOS | Select-Object SerialNumber

# 4) 只读端口探测(需 PowerShell 7 的 Test-NetConnection,或 Telnet)
Test-NetConnection 目标机 -Port 135
Test-NetConnection 目标机 -Port 445
```

任一步骤失败,按下面错误码定位。

## 5. 常见错误与排查

| 程序提示 / 错误码 | 含义 | 排查步骤 |
|---|---|---|
| `目标机离线或未开放 WMI(0x800706BA / 0x800706BE)` | RPC 服务器不可用 | ① ping 通吗?② 防火墙是否放行 135/445/动态端口?③ 目标机 Winmgmt 服务是否启动?④ 是否跨网段/被路由器隔离? |
| `权限不足 / 拒绝访问(0x80070005)` | 凭据权限不够 | ① 账号是否在目标机 Administrators 组?② 本地账号是否设了 `LocalAccountTokenFilterPolicy=1`?③ 域账号是否过期/锁定? |
| `找不到网络路径(0x80070035)` | 名称解析或网络路径问题 | ① 用 IP 代替主机名再试?② 检查 DNS/NetBIOS 解析?③ 目标机是否开启文件共享相关端口(445)? |
| `命名空间无效(0x8004100E)` | 目标机非 Windows 或 WMI 命名空间异常 | ① 确认目标是 Windows Pro/Server?② 用 `winmgmt /verifyrepository` 修复目标机 WMI 仓库 |
| `采集超时(30s)` | 网络慢或目标机 WMI 繁忙 | ① 排查网络延迟/防火墙丢包?② 目标机 CPU/磁盘高负载?③ 减少并发数(界面可调 1~32,局域网建议 4~8)? |
| 硬件字段为空 | 该项查询被目标机拒绝或值本身为空 | 常见于品牌机 BIOS 序列号无值;可接受,其余字段仍有效 |
| 软件清单为空 | 远程注册表(445)不可达且 WMI 回退失败 | ① 445 是否放行?② Remote Registry 服务?③ 该场景不阻断其他数据 |

## 6. GPO 建议(域环境一步到位)

```
计算机配置\策略\管理模板\网络\网络连接\Windows 防火墙\域配置文件:
  - "入站连接:允许"
  - 启用内置规则:Windows Management Instrumentation (WMI-In)
计算机配置\策略\Windows 设置\安全设置\系统服务:
  - Windows Management Instrumentation:自动
  - Remote Registry:自动(如需软件清单)
注册表项(若用本地管理员账号):
  - LocalAccountTokenFilterPolicy = 1
```

## 7. 生产建议

- 首次大规模采集前,先拿 2~3 台机器验证(见 §4)。
- 采集与入库分开:先"导出"留档,人工确认"比对结果"列无异常后再"一键入库",避免把疑似换机的旧记录覆盖。
- 采集频率按需(建议每周),比对列可优先关注 `疑似换机` / `新机` 标记。
