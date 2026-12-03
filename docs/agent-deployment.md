# Agent 混合采集架构部署指南（GPO 登录脚本 + 本地 Agent + HTTP 上报）

## 架构总览

```
[域控 GPO 登录脚本 ITAssetCollect.bat]
        |  net use P: \\服务器\ITAssetShare → 运行 Agent → net use P: /delete
        v
[ITAssetAgent.exe 客户端本地运行]
        |  本地读取 WMI / 注册表（100% 本机成功，不受防火墙/DCOM/UAC 远程限制）
        v
[HTTP POST JSON → ITAssetManager.Server :5188/api/agent/report]
        |  令牌校验 → Agent_Reports 暂存表 → 已知资产自动刷新
        v
[WPF Agent 采集控制台：查看上报 / 新机器一键入台账 / 生成 GPO 部署包]
```

**为什么放弃纯远程 WMI**：跨网络远程 WMI 受三重防御拦截——DCOM/WMI 命名空间权限、
Windows 防火墙（RPC 135 + 动态高位端口）、UAC 远程令牌过滤（LocalAccountTokenFilterPolicy，
报 0x80070005）。Agent 在被采集机器**本地**运行，读取本机信息属于本地操作，天然绕过全部障碍。
原远程 WMI 采集（侧栏“资产收集”）保留，作为无 Agent 机器的兜底手段。

## 一、发布 Agent（自包含单文件）

```powershell
dotnet publish ITAssetManager.Agent -c Release /p:PublishProfile=AgentFolder
```

产物：`release\Agent\ITAssetAgent.exe`（win-x64 自包含单文件，客户端无需安装 .NET 运行时）。

## 二、部署接收服务 ITAssetManager.Server

1. `dotnet publish ITAssetManager.Server -c Release`（框架依赖即可，服务器装 .NET 10 运行时）。
2. 在程序目录放置 `DbConnStr.local.txt`（完整 SQL Server 连接串，与 WPF 主程序同一格式）。
   服务的 App.config 已开启 `AllowLocalPlaintextConnStr=true`。
3. 修改 `appsettings.json`：
   - `AgentToken`：上报共享令牌（与 Agent 侧一致，务必更换默认值）。
   - `AgentPort`：默认 5188。
4. 启动服务；首次启动自动幂等补齐数据库结构（`Agent_Reports` 表、`Assets_Master.Agent_LastSeen` 列）。
5. 服务器防火墙放行入站 TCP 5188：

```powershell
New-NetFirewallRule -DisplayName "ITAsset Agent API" -Direction Inbound -Protocol TCP -LocalPort 5188 -Action Allow
```

验证：`curl http://localhost:5188/api/health` 返回 `{"status":"ok",...}`。

## 三、共享文件夹

1. 在文件服务器创建共享（如 `\\10.190.51.55\ITAssetShare`）。
2. 权限：Domain Users **只读**（共享 + NTFS 双层），防止客户端篡改 Agent。
3. 拷贝 `ITAssetAgent.exe` 与 `agent.json` 到共享根目录。

## 四、生成并配置 GPO 登录脚本

1. WPF 主界面 → **Agent 采集** → “生成 GPO 部署包…”：填写共享 UNC、盘符、API 地址、令牌、
   采集模式与已发布 exe 路径，选择输出目录，生成：
   - `ITAssetCollect.bat`（模仿 CNBYG.bat：挂载共享盘 → 本地运行 Agent → 卸载盘符）
   - `agent.json`（Agent 兜底配置）
   - `部署说明.txt`
2. 域控：组策略管理 → 目标 OU → 编辑 GPO →
   **用户配置 → 策略 → Windows 设置 → 脚本(登录/注销) → 登录** →
   将 `ITAssetCollect.bat` 复制到对话框显示的脚本目录后添加。
3. 策略生效：`gpupdate /force` 后用户重新登录即自动采集。

## 五、运行行为说明

- **静默运行**：脚本以最小化窗口运行 Agent，日志写 `%LOCALAPPDATA%\ITAssetAgent\agent.log`。
- **离线补传**：API 不可达时上报落盘 `%LOCALAPPDATA%\ITAssetAgent\spool`，下次登录自动补传。
- **单实例**：全局 Mutex 防登录脚本重复触发。
- **入库规则**：台账已有机器（序列号 → 主机名匹配）自动刷新动态字段 + 心跳；
  新机器留 `Agent_Reports` 暂存表，由 Agent 控制台人工审核后入台账。

## 六、令牌更换

同步修改三处：服务 `appsettings.json` 的 `AgentToken`、共享中 `agent.json` 的 `Token`、
登录脚本 `TOKEN` 变量。更换后重启接收服务。

## 七、排错

| 现象 | 排查 |
|---|---|
| 控制台无上报 | 客户端 `agent.log`；`net use` 共享是否挂载成功；GPO 是否生效（`gpresult /r`） |
| 401 令牌无效 | 三处令牌是否一致；服务是否重启 |
| 上报失败进 spool | 客户端到服务器 5188 是否放行（`Test-NetConnection 服务器 -Port 5188`） |
| 服务启动报数据库失败 | `DbConnStr.local.txt` 连接串是否正确；SQL Server 端口是否被占用 |
