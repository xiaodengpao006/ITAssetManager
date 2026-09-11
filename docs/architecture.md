# ITAssetManager 架构文档

> 适用范围:本仓库全部源码(截至 2026-08-12)。
> 本文档由代码阅读反推而来,仓库内原本不存在任何文档(`docs/`、`.md`、`.sql` 均无)。
>
> ⚠️ **结构快照说明**:本文 §0–§3 与 §6 描述的是 **2026-08-12 的 WinForms 版**代码结构;此后 UI 已迁移为 WPF(程序集 `ITAssetManager.Wpf`,暗色主题),WinForms 窗体源码已删除。
> **§1 项目概述已更新为当前结构**;数据库表结构(§4)与数据访问层描述仍然有效;迁移过程见 `docs/wpf-migration.md`,资产收集能力清单见 §1.5。

## 0. 架构总览

```mermaid
flowchart TB
    subgraph S1["启动流程"]
        P["Program.Main<br/>异常兜底 → 登录校验"]
        L["FormLogin<br/>账号密码校验<br/>填充 CurrentUser"]
        M["Form1 主窗体<br/>台账 / KPI / 筛选 / 右键操作"]
        P -->|"DialogResult.OK"| L --> M
    end

    subgraph S2["Views 视图层"]
        V1["Form1 主窗体 / FormAssetEdit 新增+编辑"]
        V2["FormDashboard 图表<br/>FormRecycleBin 回收站"]
        V3["FormInventory 盘点<br/>FormTransfer 转移"]
        V4["FormImport 导入 / FormQrCode 标签"]
        V5["FormWorkOrder 工单<br/>FormKnowledgeBase 知识库"]
        V6["FormUserManagement / FormChangePassword<br/>FormLogHistory 履历 / FormLogin"]
        V7["FormDictManager 字典维护<br/>FormNetworkDevices 网络设备清单"]
    end

    subgraph S3["Repositories 数据访问层"]
        R1["AssetRepository"]
        R2["UserRepository"]
        R3["InventoryRepository"]
        R4["WorkOrderRepository"]
        R5["KnowledgeBaseRepository"]
        R6["DictRepository 字典(Asset_Dict)"]
    end

    subgraph S4["服务与数据访问"]
        H["SqlHelper<br/>ExecuteTableAsync / ExecuteNonQueryAsync<br/>ExecuteInTransactionAsync / WriteLogAsync"]
        C["CryptoHelper<br/>AES 解密连接串"]
        SV["AssetDiscoveryService<br/>WMI 远程采集硬件/系统/软件"]
        H -.-> C
    end

    subgraph S5["SQL Server"]
        T1["Assets_Master 资产主表"]
        T2["Users 用户表"]
        T3["Asset_Logs 操作日志"]
        T4["Assets_Transfer_Logs 转移日志"]
        T5["IT_Troubleshooting_Logs 工单/知识库"]
        T6["Inventory_Tasks 盘点任务"]
        T7["Inventory_Details 盘点明细"]
        T8["Assets_Software 软件清单"]
    end

    M --> S2
    V1 --> R1
    V2 --> R1
    V3 --> R3
    V3 --> R1
    V4 --> R1
    V5 --> R5
    V5 --> R4
    V6 --> R2
    R1 --> H
    R2 --> H
    R3 --> H
    R4 --> H
    R5 --> H
    H --> S5

    T1 -->|"SW_No 1:N"| T3
    T1 -->|"SW_No 1:N"| T4
    T1 -->|"SW_No 1:N"| T8
    T6 -->|"Task_ID 1:N"| T7
    T7 -->|"SW_No N:1"| T1
    T5 -->|"SW_No N:1 逻辑"| T1

    M -.->|打开| SV

    V4 -.->|"直连 SqlHelper(未走仓储)"| H
    V6 -.->|"直连 SqlHelper(未走仓储)"| H
```

> 虚线即架构问题:FormImport/FormQrCode/FormLogHistory/FormLogin 部分操作绕过仓储直连 `SqlHelper`(见 §6 问题清单第 5 条)。

---

## 1. 项目概述

**BGX IT 资产管理系统**——企业内部 IT 固定资产管理桌面工具,单机直连 SQL Server。

| 项 | 值 |
|---|---|
| 解决方案 | `ITAssetManager.slnx` |
| 项目数 | 2(`ITAssetManager.Wpf` UI 程序 + `ITAssetManager` 数据层类库;测试工程 `ITAssetManager.Tests` 独立) |
| 项目文件 | `ITAssetManager.Wpf/ITAssetManager.Wpf.csproj`(UI)+ `ITAssetManager/ITAssetManager.csproj`(数据层) |
| 目标框架 | `net10.0-windows`(WinExe)/ `net10.0`(类库) |
| UI | WPF + CommunityToolkit.Mvvm 8.4.0(暗色主题、全局中文字体链 `CjkFontFamily`、统一右键菜单/滚动条) |
| 数据访问 | `Microsoft.Data.SqlClient` 7.0.2(直连 SQL Server) |
| 其他依赖 | QRCoder(二维码标签)、ClosedXML(Excel 导出)、ScottPlot.WPF 5.1.59(图表分析)、System.Management(WMI 采集) |
| 入口 | `App.xaml → LoginWindow(登录)→ MainWindow(主窗体)` |

功能范围:资产台账增删改查、多条件筛选/模糊搜索、CSV 导出、QR 资产标签(生成/保存/复制/打印)、回收站(软删除/恢复/彻底删除)、KPI 统计卡片、图表分析、设备转移、维修工单、故障知识库、盘点任务(扫码/盘盈/疑丢失/修正责任人)、用户管理、修改密码、变更履历、列宽排序记忆、**资产收集**(WMI 远程采集多台 Windows 电脑的硬件/系统/软件,汇总表格,CSV/Excel 导出,勾选一键入库)。

### 资产收集模块能力清单（31 项，完成状态）

> 本节反映**当前 WPF 版**资产收集模块（`AssetDiscoveryWindow`，取代旧 WinForms `FormAssetDiscovery`）的落地状态。
> 状态图例：✅ 已实现 · 🟡 部分实现（有可用路径，仍有体验缺口）· ❌ 缺失。
> 业务闭环：**发现 → 连接 → 采集 → 校验 → 匹配 → 差异 → 入库 → 日志 → 报告 → 历史 → 巡检**。

| # | 能力 | 状态 | 实现位置 / 说明 |
|---|---|---|---|
| 1 | 采集任务管理 | ✅ | `Discovery_Tasks` 表 + `Create/CompleteDiscoveryTaskAsync`（P1-4）；手动采集与定时巡检均落任务摘要 |
| 2 | 实时采集进度 | 🟡 | `n/N` 计数 + 逐台日志；无进度条/剩余时间（体验缺口） |
| 3 | 每台主机独立采集状态 | ✅ | `MachineDiscoveryResult.Success/ErrorMessage/FailureCategory/StatusText/ErrorToolTip`，表格着色+悬浮原因 |
| 4 | Ping/TCP/WMI/权限分离 | ✅ | `ProbeHostAsync` 四探针分离预检（P2-B3），日志逐台输出四环节独立结果 |
| 5 | 采集成功/失败原因 | ✅ | `ClassifyFailure` 五分类（RPC不可达/离线/权限不足/超时/其他）+ 可执行建议 |
| 6 | 失败设备重新采集 | ✅ | 「重采失败」按钮（P2-A1），复用并发/模式/取消，替换原失败行 |
| 7 | 自定义采集项目 | ✅ | 「自定义」模式 + 软件/防毒/显示器/电池勾选（P3），状态持久化 |
| 8 | 快速/标准/完整采集模式 | ✅ | `CollectOptions.FromMode` 预设 + `Collect` 按选项门控（P2-B1） |
| 9 | 局域网设备发现 | ✅ | `LanScanner.ScanSubnetsAsync`（Ping+ARP+DNS，自定义网段/VLAN） |
| 10 | 发现设备加入采集队列 | ✅ | `MergeHostLines`；ARP 幽灵主机默认排除（P1-3），网络扫描窗口仍展示 |
| 11 | 采集结果自动匹配台账 | ✅ | `CompareAllAsync` → `GetAssetByHostKeyAsync` |
| 12 | 序列号匹配 | ✅ | 最高优先级（`Host_SN` 精确） |
| 13 | MAC 匹配 | ✅ | `NormalizeMac` 归一化兜底（P1-1），覆盖无序列号/主机名变更场景 |
| 14 | 主机名匹配 | ✅ | 序列号为空时按 `Host_Name` |
| 15 | IP 匹配 | 🟡 | 仅用于 `MachineKey` 去重与默认资产编号（按身份而非 IP，DHCP 换 IP 不影响） |
| 16 | 台账与实际设备差异检测 | ✅ | 8 项差异 → `Discovery_Compare`（序列号/品牌/型号/CPU/内存/硬盘/OS/负责人） |
| 17 | CPU/内存/硬盘/OS 变更检测 | ✅ | `BuildCompareSummary`（差异明细 `字段 [旧 -> 新]`） |
| 18 | 变更写入资产变更履历 | ✅ | `ApplyCompareResultAsync`（P0-1）：配置变化/疑似换机写 `Asset_Logs`，防重复日志 |
| 19 | 采集历史 | ✅ | `DiscoveryHistoryWindow`：任务列表 + 总/失败主机明细 + 失败重采回放 |
| 20 | 单台设备详情 | ✅ | `MachineDetailWindow`（P2-A2）：全字段 + 失败原因 + 比对结果 + 软件清单入口 |
| 21 | 重新采集（单台） | ✅ | 「重采失败」按主机名替换；失败行可单选后再重采 |
| 22 | 批量重采失败设备 | ✅ | 「重采失败」按钮批量执行（P2-A1） |
| 23 | 采集统计 | ✅ | `DiscoveryStatsWindow`（硬盘类型/显示器/设备类型/OS/电池健康/失败原因） |
| 24 | 采集报告 | ✅ | 自动落盘 `%LOCALAPPDATA%\ITAssetManager\reports` + 手动 CSV/Excel/报告 |
| 25 | WMI 脚本执行审计 | ✅ | `Wmi_Script_Logs` + 审计窗口（P3）：生成/导出记录 + 人工标记已执行，全程可追溯 |
| 26 | 采集日志 | 🟡 | 窗口日志 + 报告文件；`AppLogger` 已接入应用级错误但未接采集路径明细 |
| 27 | 大规模主机并发采集 | ✅ | 并发可配置 1~32（设置持久化，默认 4），`SemaphoreSlim` 调度 |
| 28 | CancellationToken 取消 | ✅ | `_cts/_scanCts/_patrolCts` 贯穿窗口/服务层/定时巡检 |
| 29 | 超时 | ✅ | 单台 `MachineTimeout=30s` + `CollectWithTimeoutAsync` |
| 30 | 重试机制 | ✅ | 指数退避 1s→15s + `IsTransientFailure`（仅超时/其他重试） |
| 31 | 并发数量限制 | ✅ | 并发下拉 1~32 可调，采集/预检/巡检共用 |
| + | 定时自动巡检（扩展） | ✅ | `DispatcherTimer` 周期采集 → 自动比对写履历 → 驱动 `Discovery_Tasks`；未匹配新设备不自动入库 |

> 结论：31 项全部闭环（29 ✅ / 2 🟡——#2 进度条、#26 采集日志落盘为后续体验优化项）。

## 2. 目录结构与分层职责

"分层"是**文件夹约定**,所有代码位于同一个程序集、同一个 `ITAssetManager` 命名空间内(非工程级分层)。

```
ITAssetManager/
├── Program.cs                        ← 入口(被放进了 Models 目录,见 §6 问题清单)
├── UITheme.cs                        ← 全局主题引擎(按钮/表格/标签样式、圆角、渐变)
├── Core (核心层)/
│   ├── CurrentUser.cs                ← 静态会话状态(账号/姓名/角色/IsAdmin)
│   └── App.config                    ← AES 密文连接串
├── Models (数据模型层)/
│   ├── User.cs / Asset.cs            ← POCO 实体(带 DisplayName 供表格渲染)
│   ├── AssetDiscoveryModels.cs       ← 资产收集模型(采集结果/软件清单/凭据)
│   ├── SqlHelper.cs                  ← 数据访问门面(全异步,见 §4)
│   ├── CryptoHelper.cs               ← AES 加解密(连接串混淆)
│   └── Program.cs                    ← 应用入口
├── Repositories (数据访问层)/
│   ├── AssetRepository.cs            ← 资产:筛选/CRUD/回收站/统计/转移/图表/建表迁移
│   ├── UserRepository.cs             ← 用户:登录校验/增删改/密码
│   ├── WorkOrderRepository.cs        ← 维修工单
│   ├── InventoryRepository.cs        ← 盘点任务与明细
│   ├── KnowledgeBaseRepository.cs    ← 知识库检索/删除
│   ├── SoftwareRepository.cs         ← 资产软件清单(Assets_Software 整批替换)
│   └── DictRepository.cs             ← 字典表(Asset_Dict):设备类型/状态规范值,建表+种子+增删
├── Services (服务层)/
│   └── AssetDiscoveryService.cs      ← 资产收集:WMI 远程采集硬件/系统/软件/杀软
├── Utils (工具层)/
│   └── GridSettings.cs               ← 表格列宽/排序记忆(%LOCALAPPDATA% 持久化)
└── Views (视图层)/
    ├── Form1(.cs/.Designer)          ← 主窗体:资产台账 + KPI + 筛选 + 右键菜单
    ├── FormLogin                     ← 登录
    ├── FormAssetEdit                 ← 新增/编辑统一窗体(双模式,读取全部字段)
    ├── FormDictManager               ← 字典维护(设备类型/状态,管理员)
    ├── FormNetworkDevices            ← 网络设备清单(打印机/路由器/交换机,按楼层)
    ├── FormDashboard                 ← 图表分析(饼图/柱状图,按状态/部门/类型/厂区)
    ├── FormImport                    ← Excel 批量导入
    ├── FormQrCode                    ← 资产标签(二维码合成/打印)
    ├── FormRecycleBin                ← 回收站
    ├── FormTransfer                  ← 设备转移
    ├── FormInventory                 ← 盘点中心(扫码录入)
    ├── FormAssetDiscovery            ← 资产收集(多主机 WMI 采集/导出/入库)
    ├── FormWorkOrder                 ← 报修登记
    ├── FormKnowledgeBase             ← 知识库
    ├── FormUserManagement            ← 用户管理
    ├── FormChangePassword            ← 修改密码
    ├── FormLogHistory                ← 变更履历
    └── AssetConstants.cs             ← 状态常量(AssetStatus) + 设备类型规范(AssetDeviceTypes)
```

### 各层职责速查

| 层 | 职责 | 现状 |
|---|---|---|
| Views | 界面交互、事件驱动、部分业务编排、MessageBox/UIMessageBox 反馈 | 仍含裸 SQL(见 §6) |
| Repositories | 拼 SQL + 参数化、DTO 映射、调用 SqlHelper | 已全量真异步(见 async-migration-analysis) |
| Models | POCO 实体 | 被 SqlHelper/CryptoHelper/Program 混入 |
| Core | 会话状态 + 配置 | 仅 2 个文件 |
| Utils | 无状态工具 | 仅网格设置 |

## 3. 启动流程与数据流

```
Program.Main
  └─ 注册 UI 线程/AppDomain 未捕获异常兜底
  └─ FormLogin.ShowDialog()
       └─ 校验通过(成功即填充 CurrentUser)→ DialogResult.OK
  └─ Application.Run(new Form1())
       └─ Form1_Load: 主题应用、权限按钮显隐、筛选下拉动态加载(异步)
       └─ Form1_Shown: EnsureSchema 自动补列 → LoadDataAsync 加载台账

视图 ──调用──> Repository ──调用──> SqlHelper ──> Microsoft.Data.SqlClient ──> SQL Server
                (拼 SQL/参数化)      (建连接/执行)            │
                    ▲                                          └─ 连接串:App.config 密文
                    │                                             CryptoHelper.AES 解密(静态初始化时一次)
                    └── 写日志:SqlHelper.WriteLog → Asset_Logs
```

关键设计点:

- **会话**:`CurrentUser` 为静态类,登录后写入 `Username / RealName / Role`,全应用以 `CurrentUser.IsAdmin` 控制功能可见性(**纯 UI 级权限**)。
- **连接串**:App.config 中 `DbConnStr` 为 AES-CBC 密文,`SqlHelper` 静态字段初始化时经 `CryptoHelper.Decrypt` 还原;密钥/IV 硬编码在源码中。
- **异步模式**:已全链路改造为真异步 ADO.NET——SqlHelper 提供 4 个 Async 方法,仓储与视图直接 `await`,源码无 `Task.Run`(详见 `docs/async-migration-analysis.md`)。
- **并发防护**:`_loadVersion`(Form1)/`_chartVersion`(FormDashboard)版本号丢弃过期查询结果,防止快速切换时旧数据覆盖新数据。
- **软删除**:`Assets_Master.IsDeleted / DeletedAt` 由 `AssetRepository.EnsureSchemaAsync()` 在启动时自动补列(自动迁移)。
- **设备类型规范**:`AssetDeviceTypes` 是唯一权威列表(新增/编辑窗体下拉、主窗体筛选、导入模板共用);网络设备字段(名称/IP/楼层)仅对打印机/路由器/交换机显示。
- **字典体系**:运行时可维护的下拉值体系（`Asset_Dict`），覆盖 设备类型/状态/厂区/部门/品牌，操作流程见 `docs/dict-guide.md`。
- **审计日志**:写操作统一走 `SqlHelper.WriteLog` 落 `Asset_Logs`,失败静默吞掉不阻断主流程。
- **权限**:非管理员隐藏新增/编辑/报废/删除/回收站/用户管理入口,盘点窗体禁用建任务/归档/删除按钮。

## 4. 数据库表结构(由仓储 SQL 反推)

> ⚠️ 仓库内**没有任何建表脚本**(`.sql`/Migration),下表列/类型/约束依据仓储与视图中的 SQL 语句推断,`*` 标注为推断项。

### Users — 系统用户
| 列 | 推断类型 | 说明 |
|---|---|---|
| User_ID | int, PK, 自增* | `ORDER BY User_ID DESC`, `Convert.ToInt32` |
| Username | nvarchar | 登录账号 |
| Password | nvarchar | **PBKDF2+盐 哈希**(`CryptoHelper.HashPassword`);旧明文登录校验通过后自动升级为哈希(见 `PasswordHashTests`) |
| Real_Name | nvarchar | 真实姓名(记录日志用) |
| Role | nvarchar | `Admin` / `User` |

### Assets_Master — 资产主表
| 列 | 推断类型 | 说明 |
|---|---|---|
| SW_No | nvarchar, PK | 资产编号 |
| Site | nvarchar | 厂区 |
| Department | nvarchar | 使用部门 |
| Device_Type | nvarchar | 设备类型;**规范值列表**见 `AssetDeviceTypes`(台式电脑/笔记本电脑/显示器/服务器/安卓手机/苹果手机/平板电脑/路由器/交换机/打印机);旧英文值(Desktop 等)由 `EnsureSchemaAsync` 启动时一次性映射 |
| Brand / Model | nvarchar | 品牌 / 型号 |
| Host_SN | nvarchar | 序列号(注意带方括号 `[Host_SN]`,保留字) |
| Host_Name | nvarchar | 主机名 |
| Asset_Name | nvarchar, null | 设备名称(网络设备:打印机等),`EnsureSchemaAsync` 自动补列 |
| IP_Address | nvarchar, null | IP 地址(路由器/交换机/打印机),`EnsureSchemaAsync` 自动补列 |
| Floor | nvarchar, null | 楼层(路由器/交换机/打印机),`EnsureSchemaAsync` 自动补列 |
| Processor / RAM / Hard_disk / OS / Antivirus | nvarchar | 硬件与软件信息 |
| Owner_Chinese_Name | nvarchar | 责任人姓名 |
| STATUS | nvarchar | 状态;已统一为**中文规范值**(在用/闲置/备用/维修中/借出/报废),存量英文值由 `EnsureSchemaAsync` 启动迁移一次性映射;KPI/筛选/染色保留中英双语兼容 |
| Buy_Date | nvarchar | 购买日期(**按字符串存储**) |
| UpdatedAt | datetime | 最后修改时间 |
| IsDeleted | int, default 0 | 软删除标记,`EnsureSchema` 自动补列 |
| DeletedAt | datetime, null | 删除时间,`EnsureSchema` 自动补列 |

### Asset_Logs — 资产操作日志
| 列 | 说明 |
|---|---|
| Log_ID* | PK, 自增* |
| SW_No | 关联资产 |
| Action_Type | 操作类型:新增设备/修改设备/删除设备/恢复设备/彻底删除/设备报废/设备转移/设备维修/盘点修正/批量导入 |
| Change_Details | 变更详情(文本) |
| Operator | 操作人(真实姓名) |
| Log_Time | datetime, `GETDATE()` |

### Assets_Transfer_Logs — 设备转移日志
`SW_No, Host_Name, From_Owner, From_EmpNo, From_Dept, From_Date, To_Owner, To_EmpNo, To_Title, To_Dept, To_Date, Remark`
(转移事务 = 一条 INSERT + 一条 UPDATE 主表,由单条批处理 SQL 内嵌 `BEGIN TRANSACTION` 完成)

### IT_Troubleshooting_Logs — 维修工单 / 知识库(共用一张表)
| 列 | 说明 |
|---|---|
| Ticket_ID | PK, 自增*,界面显示为"工单号" |
| Repair_Date | 维修日期 |
| Issue_Category | 问题分类 |
| SW_No | 关联资产(可空) |
| Requester | 报修人 |
| Symptom / Solution | 故障现象 / 解决方案 |
| Keywords | 关键字标签(检索用) |
| Is_Resolved | bit, 0/1 → "待跟进"/"已解决" |
| Handler | 处理人 |

### Inventory_Tasks — 盘点任务
| 列 | 说明 |
|---|---|
| Task_ID | PK, 自增 |
| Task_Name | 任务名称 |
| STATUS | 状态;INSERT 时未赋值(推断默认),`FinishTaskAsync` 置为 `已完成` |
| Created_By | 创建人 |

### Inventory_Details — 盘点明细
| 列 | 说明 |
|---|---|
| Detail_ID | PK, 自增 |
| Task_ID | 关联任务 |
| SW_No | 资产编号 |
| Scan_Status | `待盘点` / `已盘点` / `疑丢失` |
| Scan_Time | datetime, null |
| Operator | 盘点人 |

### Assets_Software — 资产软件清单(资产收集功能,建表由 `EnsureSoftwareTableAsync` 自动迁移)
| 列 | 说明 |
|---|---|
| Software_ID | PK, 自增 |
| SW_No | 关联资产 |
| Display_Name | 软件名称 |
| Display_Version | 版本号 |
| Publisher | 发布商 |

### Asset_Dict — 字典表(设备类型/状态/厂区/部门/品牌规范值,建表由 `DictRepository.EnsureSchemaAsync` 自动迁移+种子)
| 列 | 说明 |
|---|---|
| Dict_ID | PK, 自增 |
| Dict_Type | `DeviceType` / `Status` / `Site` / `Department` / `Brand` |
| Dict_Value | 规范值,与 (Dict_Type, Dict_Value) 唯一约束 |
| Sort_Order | 排序 |
| Is_Active | 启用标记(默认 1) |

说明:新增/编辑窗体下拉(设备类型/状态/厂区为封闭列表,部门/品牌为开放值)、主窗体筛选均从字典加载(可与库中历史值并存);管理员可在 `FormDictManager` 界面新增/删除/重命名/启用-停用/一键同步字典值,**加新设备类型不再需要改代码**。

- **重命名**:事务中同步更新 `Assets_Master` 对应列(列名由 `DictRepository.DictColumn` 内部映射,无注入风险)。
- **停用**:`Is_Active=0` 的值不进下拉但保留在库,避免误删历史数据。
- **一键同步**:`SyncFromAssetsAsync` 把 `Assets_Master` 中不在字典的历史值批量补录。
- **导入校验**:`FormImport` 导入时按字典标记 厂区/部门/设备类型 的未知值,完成后汇总提示(不影响导入)。

种子数据来自 `AssetDeviceTypes` / `AssetStatus` 常量及内置厂区,仅当类型为空时写入,不会覆盖用户自定义值。

### Discovery_Tasks — 采集任务（资产收集 / 定时巡检摘要,由 `AssetRepository.EnsureSchemaAsync` 幂等建表)
| 列 | 类型 | 说明 |
|---|---|---|
| Task_ID | int, PK 自增 | 任务编号 |
| Task_Name | nvarchar(200) | 任务名称（资产采集/定时巡检 + 时间 + 台数） |
| Started_At | datetime2, 默认 GETDATE() | 开始时间 |
| Finished_At | datetime2, null | 完成时间（进行中为 null） |
| Total_Hosts | int, 默认 0 | 本批主机数 |
| Success_Count | int, 默认 0 | 成功数 |
| Failed_Count | int, 默认 0 | 失败数 |
| Status | nvarchar(20), 默认 进行中 | 进行中 / 已完成 / 已取消 |
| Summary | nvarchar(500), null | 结果摘要（匹配/未匹配/五类失败统计） |
| Operator | nvarchar(50), null | 操作人（姓名冗余） |
| Hosts_Total | nvarchar(MAX), null | 本批全部主机列表（逗号分隔，供历史展示） |
| Hosts_Failed | nvarchar(MAX), null | 失败主机列表（「采集历史→重采失败」回放数据源） |

索引:PK + `IX_Discovery_Tasks_Started_At`(Started_At DESC)。**零外键**——主机以文本列表冗余存储（非 SW_No 关联，任务与资产解耦），只追加不修改历史。

### Wmi_Script_Logs — WMI 放行脚本审计（由 `EnsureSchemaAsync` 幂等建表)
| 列 | 类型 | 说明 |
|---|---|---|
| Log_ID | int, PK 自增 | 审计编号 |
| Action_Type | nvarchar(20), 默认 导出 | 动作（导出；脚本在目标机手动执行，程序无法自动感知） |
| Host_Count | int, 默认 0 | 脚本目标主机数 |
| Hosts | nvarchar(MAX), null | 目标主机列表 |
| Script_Path | nvarchar(500), null | 脚本保存路径 |
| Operator | nvarchar(50), null | 生成人 |
| Generated_At | datetime2, 默认 GETDATE() | 生成时间 |
| Executed_At | datetime2, null | 已执行时间（人工标记回填） |
| Executed_By | nvarchar(50), null | 执行标记人 |

索引:PK + `IX_Wmi_Script_Logs_Generated_At`(Generated_At DESC)。**零外键**——目标主机以文本冗余存储，与资产表无关联（脚本针对整批主机，不绑定单资产）。

### 新增审计表关系小结（实库核对 2026-08-15）

`Discovery_Tasks` / `Wmi_Script_Logs`（连同网络模块的 `Network_Check_Logs`）是**模块级独立审计表**：

- 全部**零外键**——不引用 Assets_Master / Users，无级联/孤儿风险，删除资产不影响审计记录；
- 主机/IP 以**逗号分隔文本冗余存储**（非规范化），任务与脚本针对整批主机、不绑定单资产，故不建 SW_No；
- `Operator / Executed_By` 存姓名文本，与 `Asset_Logs.Operator` 同约定（全库不建 Users 外键）；
- 追加型只写不改，时间列索引支撑倒序查询（采集历史/审计窗口）。

关系:Assets_Master ←1:N→ Asset_Logs / Assets_Transfer_Logs / Inventory_Details / Assets_Software;Inventory_Tasks ←1:N→ Inventory_Details;IT_Troubleshooting_Logs.SW_No → Assets_Master(逻辑外键,代码内无级联约束)。

## 5. 关键机制备忘

- **权限矩阵**:Admin 可见/可操作全部功能;User 仅查询、导出、复制信息、知识库、工单登记、修改密码;盘点窗体内 User 不可建任务/归档/删任务。
- **回收站**:软删除(IsDeleted=1)→ 回收站列表 → 恢复(IsDeleted=0)或彻底删除(事务内先删 Asset_Logs 再删主表,仅限已软删除行)。
- **KPI 卡片**:点击卡片联动状态筛选(赋值下拉框触发 SelectedIndexChanged 自动加载,避免重复加载)。
- **CSV 导出**:按当前筛选条件重查全量数据;RFC4180 引号转义 + 防 Excel 公式注入(`= + - @` 前缀加 `'`)。
- **网格记忆**:`GridSettingsHelper` 将列宽/显隐/排序持久化到 `%LOCALAPPDATA%\ITAssetManager\gridsettings.json`。主窗体网格为 Fill 比例填充模式(`UITheme.EnableGridProportionalFill`),存储以 `FillWeight` 比例权重为主、旧格式像素 `Width` 兼容回退,不同分辨率/窗口大小下打开观感一致。
- **异常兜底**:`Application.ThreadException` 与 `AppDomain.UnhandledException` 弹窗提示,防止程序崩溃。

## 6. 设计问题清单

按严重程度排序。编号与 `docs/` 其他文档引用一致。

### 6.1 安全类
1. ~~密码明文存储且参与 SQL 比较~~ **已修复**:`CryptoHelper.HashPassword`(PBKDF2+盐)哈希化,登录改为取回存储值校验、旧明文自动升级为哈希;`ResetPasswordAsync` 改为生成随机临时密码(见 `PasswordHashTests`)。
2. **AES 密钥/IV 硬编码在源码并已提交**,IV 固定——连接串"加密"仅为混淆,拿到源码即可还原(密钥就在 `CryptoHelper.cs` 里,与密文同仓)。
3. **权限纯 UI 级**:`CurrentUser.IsAdmin` 只控制按钮可见性;桌面单机内无服务端强制,客户端被绕过即越权。
4. (正面)SQL 基本全部参数化,`GetDistinctOptions` 有列白名单防注入,CSV 导出有公式注入防护。

### 6.2 架构类
5. **"分层"停留在文件夹层面**:Form1/FormImport/FormLogin/FormLogHistory/FormQrCode/FormTransfer 中仍有大量裸 `SqlHelper` 调用与内联 SQL;`Form1` 的"一键报废"直接写 SQL 并绕过刚建好的仓储层;无接口、无 DI、依赖注入全部 `new` 实例化,不可单元测试。
6. **伪异步**:全部 `async` 实为 `await Task.Run(同步ADO.NET)`,占线程池、无取消机制、无真正 I/O 异步。**(已于 2026-08-12 全链路修复,见 `docs/async-migration-analysis.md`;仍缺取消令牌)**。
7. **事务逻辑重复**:`SqlHelper.ExecuteInTransaction` 已存在,但 `TransferAssetAsync` 用内嵌 `BEGIN TRANSACTION…COMMIT` 的批处理 SQL 自行实现事务;`InventoryRepository.DeleteTaskBatchAsync` 两次 ExecuteNonQuery 无事务。

### 6.3 可维护性类
8. **重复代码**:`AssetRepository` 两个 `UpdateAssetAsync` 重载(强类型 / 16 参)SQL 完全相同;`AddUserAsync` 同理重复;`GetFilteredAssetListAsync` 与 `GetAssetBySwNoAsync` 两种字段映射风格(中文别名列 vs 物理列名)并存。
9. ~~命名与领域混乱~~:~~`Form2`/`Form3` 遗留命名~~ **已合并为 `FormAssetEdit`**;~~状态值中英文混存~~ **已迁移为中文规范值**(在用/闲置/备用/维修中/借出/报废,存量英文值启动时自动映射),设备类型与状态均由 `Asset_Dict` 字典表约束;`App.config` 的 `providerName` 写 `System.Data.SqlClient` 实际使用 `Microsoft.Data.SqlClient`。
10. **模型层名不副实**:`SqlHelper`/`CryptoHelper`/`Program.cs` 位于 Models 目录;`BuyDate` 用字符串存储(排序/区间查询受限)。
11. **死代码**:空事件处理器(`输入姓名_Click`、`dataGridView1_CellContentClick`、`contextMenuStrip1_Opening`、`Form1` 中部分预留控件)。

### 6.4 仓库卫生
12. **无任何文档**:无 `docs/`、无 `.md`、无建表脚本;数据库结构只能从 SQL 反推(本文 §4 即为此产物)。
13. **提交了构建/生成物**:`tree.txt`(UTF-16 的 `tree /F` 输出,乱码)、`repomix-output.txt`(整仓合并文本)、根目录 `Web.config`(与本 WinForms 应用无关的遗留物)。
14. 无测试、无 CI;`net10.0-windows` 依赖较新的运行时。

## 7. 维护注意事项

- 改 SQL 时同步核对 §4 表结构;新增列如属回收站类功能,需接入 `EnsureSchema` 的自动迁移逻辑。
- 写操作记得走 `WriteLog` 保留审计;日志失败不应阻断主流程(现状即如此)。
- 新增筛选下拉先考虑 `GetDistinctOptions` 动态加载,不要硬编码列表。
- 状态值尽量统一英文常量(参考 `AssetStatus`),存量中英文混存数据需清洗。
- `SqlHelper` 已 100% 异步化:四个公共方法全为 Async 版本,`EnsureSchemaAsync` 亦为异步,源码无任何同步数据访问调用。
- 资产收集(WMI 远程采集)的端口/防火墙/凭据/GPO 前置条件与错误排查见 `docs/wmi-deployment-checklist.md`。
