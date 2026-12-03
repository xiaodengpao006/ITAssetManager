# ITAssetManager 系统架构设计文档

> 适用范围：当前 **WPF 现代企业版**（`ITAssetManager.Wpf`，工业级深色科技蓝主题）及数据层类库（`ITAssetManager`）。
> 本文档全面梳理了系统基于 MVVM、单页架构（SPA）12 大工作台、五大业务域、WMI 局域网探活与全网软件合规审计的技术实现。

---

## 0. 系统总体架构图

```mermaid
flowchart TB
    subgraph UI_Layer["WPF 展现层 (ITAssetManager.Wpf)"]
        direction TB
        App["App.xaml<br/>全局资源 / 主题令牌 / 字体链 / 异常兜底"]
        Login["LoginWindow<br/>PBKDF2 身份认证 / 会话初始化"]
        Main["MainWindow<br/>五大业务域侧边栏 + 常用功能置顶收藏区"]
        VM["MainViewModel (CommunityToolkit.Mvvm)<br/>KPI 联动 / 筛选状态 / 抽屉数据流 / 工作台路由调度"]
        Host["WorkbenchHost<br/>12 大 SPA 业务工作台缓存与原地挂载宿主"]
        
        App --> Login --> Main
        Main <--> VM
        Main --> Host
    end

    subgraph Workbenches["12 大 SPA 业务工作台"]
        WB1["电脑终端台账<br/>(主台账 / 详情抽屉)"]
        WB2["软件全景与合规审计<br/>(分布/授权/黑名单/规则)"]
        WB3["网络设备与外设<br/>(楼层/IP/探活)"]
        WB4["综合分析大盘<br/>(ScottPlot 原生图表看板)"]
        WB5["周期资产盘点<br/>(移动扫码/盈亏核对)"]
        WB6["维修工单<br/>(故障报修与流转)"]
        WB7["IT 运维知识库<br/>(Wiki/智能相似推荐)"]
        WB8["服务连通性监控<br/>(Ping/TCP/HTTP/SLA)"]
        WB9["IT 运维门户导航<br/>(内网服务/控制台直达)"]
        WB10["资产回收站<br/>(软删除/一键恢复/清空)"]
        WB11["数据字典维护<br/>(类型/状态/事务改写)"]
        WB12["系统用户与权限<br/>(账号/角色/密码重置)"]
        Host --- WB1 & WB2 & WB3 & WB4 & WB5 & WB6 & WB7 & WB8 & WB9 & WB10 & WB11 & WB12
    end

    subgraph Service_Layer["业务与采集服务层"]
        SV1["AssetDiscoveryService<br/>WMI 跨网段并发采集 / 四探针分离预检"]
        SV2["SoftwareExcelExporter<br/>ClosedXML 商业授权合规与安全审计整改单导出"]
        SV3["InventoryExcelExporter<br/>BGX 模板引擎盘点汇总报表导出"]
        SV4["CjkFontResolver<br/>Windows 原生 ClearType 指令优先 + 普惠体图表隔离"]
    end

    subgraph Data_Layer["数据持久与访问层 (ITAssetManager)"]
        AR["AssetRepository (资产主表/软删除/履历/差异比对)"]
        SR["SoftwareRepository (软件台账/授权席位合规/违规审计/策略库)"]
        UR["UserRepository (用户/角色/PBKDF2 哈希安全)"]
        DR["DictRepository (数据字典/级联改写/一键同步)"]
        IR["InventoryRepository (盘点任务与明细流转)"]
        WR["WorkOrderRepository & KnowledgeBaseRepository"]
        SH["SqlHelper (全异步 ADO.NET / 事务管道 / 审计日志)"]
        
        AR & SR & UR & DR & IR & WR --> SH
    end

    subgraph DB["SQL Server 数据库 (ITAssetDb)"]
        T_Asset["Assets_Master (资产主表)"]
        T_Soft["Assets_Software (终端软件清单)"]
        T_Policy["Software_Policies (合规与黑名单策略)"]
        T_User["Users (系统用户与密码哈希)"]
        T_Log["Asset_Logs (操作审计日志)"]
        T_Transfer["Assets_Transfer_Logs (设备调拨转移)"]
        T_Trouble["IT_Troubleshooting_Logs (工单与知识库)"]
        T_InvTask["Inventory_Tasks (盘点任务)"]
        T_InvDetail["Inventory_Details (盘点明细)"]
        T_Dict["Asset_Dict (标准数据字典)"]
        T_DiscTask["Discovery_Tasks (网络采集任务)"]
        T_WmiLog["Wmi_Script_Logs (放行脚本审计)"]
        
        SH --> DB
    end

    WB1 & WB3 & WB10 --> AR
    WB2 --> SR
    WB4 --> AR & SR
    WB5 --> IR
    WB6 & WB7 --> WR
    WB11 --> DR
    WB12 --> UR
```

---

## 1. 工程与项目结构

| 模块工程 | 职责定位 | 核心依赖与技术栈 |
|---|---|---|
| **`ITAssetManager.Wpf`**<br/>(WPF 桌面主程序) | 现代企业级客户端，承载 12 大 SPA 工作台、五大业务域侧边栏、MVVM 双向绑定、矢量图标体系、Windows 原生 ClearType 文本排版及 ScottPlot 统计大盘。 | .NET 10.0-windows / C# 13<br>CommunityToolkit.Mvvm 8.4.0<br>ScottPlot.WPF 5.1.59 / SkiaSharp<br>QRCoder (资产二维码合成)<br>ClosedXML (专业 Excel 报表导出) |
| **`ITAssetManager`**<br/>(核心业务类库) | 独立数据访问与业务计算层，包含全部强类型实体（Models）、仓储层（Repositories）、WMI 跨网段并发采集引擎（AssetDiscoveryService）及全异步 SQL 管道。 | .NET 10.0 / C# 13<br>Microsoft.Data.SqlClient 7.0.2<br>System.Management (WMI / CIM)<br>全链路纯异步 ADO.NET（无伪异步） |
| **`uitest/wpf-smoke`**<br/>(自动化冒烟测试) | 全量窗体 BAML 编译加载检测、12 大 SPA 工作台路由挂载测试、ClearType 字体解析校验、Phase 2 软件合规计算断言及 Excel 导出引擎回归。 | 单独立项自动化 Smoke 验证工程，执行 `dotnet run --project uitest/wpf-smoke` |

---

## 2. 核心架构设计特征

### 2.1 12 大 SPA 工作台原地挂载体系 (`WorkbenchHost`)
- **设计初衷**：告别传统管理软件频繁弹出模态/非模态窗口导致的任务割裂、遮挡和闪烁问题；
- **实现机制**：
  - `WorkbenchHost` 作为用户控件容器，对已实例化的工作台（如 `GlobalSoftwareWindow`、`DashboardWindow` 等）进行单例或轻量缓存；
  - 主窗口通过 `SwitchToWorkbench(tag)` 驱动，顶部标题、业务副标题、图标与工作区内容瞬时同步联动；
  - 采集、扫描等后台异步任务在后台继续平稳推进，切出工作台不丢失执行状态。

### 2.2 五大业务域与置顶收藏系统
- **业务领域划分**：
  1. `硬件资产`：电脑终端台账、网络设备与周边外设、资产回收站；
  2. `软件与授权`：软件全景与合规审计（Phase 2 全新工作台）；
  3. `自动发现与清点`：网络扫描探测清点、Agent 采集控制台、周期资产盘点；
  4. `运维服务`：综合分析大盘、维修工单、IT 运维门户导航、服务连通性监控、IT 运维知识库；
  5. `系统管理`：数据字典维护、系统用户管理、批量导入、变更履历、二维码标签、设备转移。
- **置顶收藏体系**：支持用户点击导航项右侧星标（☆/★）置顶，支持按住拖拽自由重排序，布局按当前登录账号持久化到本地 JSON。

### 2.3 软件全景与安全审计系统 (Phase 2)
- **数据流转**：
  - 终端侧由 WMI / CIM 及注册表卸载项收集软件清单；
  - 服务端统一入库至 `Assets_Software` 表并完成多维度归一化；
  - 核心分析引擎在内存与数据库中双向比对 `Software_Policies`（策略库）：
    - **正版授权管控**：实装数 vs 采购上限，实时计算超配违规、满额与闲置富余；
    - **高危违规审计**：全网端侧秒级拦截黑名单软件，按高危/中危/提示分级；
    - **整改与报告**：双击违规终端穿透资产卡片整改，ClosedXML 一键导出合规报告与整改单。

### 2.4 原生亚像素 ClearType 渲染与图表字体隔离
- **WPF 文本清晰度困境突破**：
  - 第三方嵌入字体（如阿里巴巴普惠体 65-Medium）因缺乏 Windows 物理 ClearType Bytecode Hinting 微调指令，在标准 1080p 屏幕小字号（12-14px）下极易发糊发灰且笔画粘连；
  - 解决方案：`CjkFontResolver.cs` 将系统内置带物理 Hinting 的 `Microsoft YaHei UI`、`Segoe UI` 前置为 WPF 文本链第一优选，注入 `RenderOptions.ClearTypeHint="Enabled"` 与 `TextFormattingMode="Display"`；
- **图表字体隔离**：
  - 嵌入的阿里巴巴普惠体 3.0 独立绑定给 SkiaSharp / ScottPlot 图表，彻底解决图表中文方块缺字问题，实现“界面锐利 ClearType”与“图表精美普惠体”各司其职。
- **表格渲染性能与无损抗锯齿**：
  - 彻底去除 DataGridRow 选中时的 `Opacity` 渐变动画，避免 WPF 强制调用离屏 Alpha RenderTarget 导致亚像素 ClearType 降级为灰度模糊。

---

## 3. 数据库表结构全景 (SQL Server)

数据库采用全自动幂等迁移（`EnsureSchemaAsync` / `EnsureSoftwarePoliciesTableAsync`），升级发布无需手工刷 SQL。

### 3.1 核心业务表清单

| 表名 | 说明 | 关键主键 / 索引 |
|---|---|---|
| **`Assets_Master`** | 资产主表（记录全生命周期状态、配置、使用者及硬件信息） | PK: `SW_No`<br>软删除: `IsDeleted`, `DeletedAt` |
| **`Assets_Software`** | 终端已安装软件清单（记录各设备软件名、版本、厂商） | PK: `Software_ID` (自增)<br>FK: `SW_No` 关联资产 |
| **`Software_Policies`** | 软件合规与安全审计策略库（正版授权套数、黑名单与风险等级） | PK: `Policy_ID` (自增)<br>唯一约束: `Software_Pattern` |
| **`Users`** | 系统操作员与管理员（存储 PBKDF2 加盐哈希密码） | PK: `User_ID` (自增)<br>唯一约束: `Username` |
| **`Asset_Logs`** | 资产变更全生命周期操作日志（操作人、时间、变更字段前后对照） | PK: `Log_ID` (自增)<br>索引: `SW_No`, `Log_Time` |
| **`Assets_Transfer_Logs`** | 资产调拨与转移日志（调拨人、接收人、部门变动历史） | PK: `Transfer_ID` (自增) |
| **`IT_Troubleshooting_Logs`** | 维修工单与运维知识库（记录报修现象、解决方案、解决状态） | PK: `Ticket_ID` (自增) |
| **`Inventory_Tasks`** | 周期盘点任务（盘点名称、盘点状态、创建人） | PK: `Task_ID` (自增) |
| **`Inventory_Details`** | 盘点明细（待盘点 / 已盘点 / 疑丢失，记录扫码时间与操作人） | PK: `Detail_ID` (自增)<br>FK: `Task_ID`, `SW_No` |
| **`Asset_Dict`** | 标准数据字典（设备类型、状态、厂区、部门、品牌标准值） | PK: `Dict_ID` (自增)<br>唯一约束: `(Dict_Type, Dict_Value)` |
| **`Discovery_Tasks`** | 网络扫描探测任务与巡检记录（主机总数、成功/失败数、摘要） | PK: `Task_ID` (自增)<br>索引: `Started_At` |
| **`Wmi_Script_Logs`** | WMI 放行批处理脚本生成与人工执行审计追溯记录 | PK: `Log_ID` (自增) |

---

## 4. 软件合规策略表 (`Software_Policies`) 规范

```sql
CREATE TABLE [dbo].[Software_Policies] (
    [Policy_ID]        INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    [Software_Pattern] NVARCHAR(100)     NOT NULL, -- 软件匹配特征词(如 AutoCAD, 向日葵)
    [Policy_Type]      NVARCHAR(20)      NOT NULL, -- License (商用正版) / Blacklist (黑名单违规)
    [Max_Seats]        INT               NOT NULL DEFAULT 0, -- 采购席位上限
    [Risk_Level]       NVARCHAR(20)      NOT NULL DEFAULT '高危', -- 高危 / 中危 / 提示
    [Remark]           NVARCHAR(500)     NULL,     -- 策略说明 / 采购备注
    [Created_At]       DATETIME2         NOT NULL DEFAULT GETDATE(),
    [Updated_At]       DATETIME2         NOT NULL DEFAULT GETDATE()
);
CREATE UNIQUE INDEX [IX_Software_Policies_Pattern] ON [dbo].[Software_Policies]([Software_Pattern]);
```

出厂内置策略种子库（初次建表时自动植入）：
- **商用正版管控类（License）**：AutoCAD、Microsoft Office、Photoshop、IntelliJ IDEA、Windows Server；
- **高危黑名单拦截类（Blacklist）**：向日葵远程控制、ToDesk、TeamViewer、AnyDesk、百度网盘、迅雷、比特彗星、各类挖矿与代理工具。

---

## 5. 安全与数据保护架构

1. **密码安全**：全量采用 `CryptoHelper.HashPassword`（PBKDF2-SHA256 算法，16 字节高强度随机盐 + 100,000 次迭代），防范彩虹表与碰撞攻击；
2. **防注入与数据安全**：
   - 数据库交互 100% 采用参数化命令（`SqlParameter`）；
   - 数据导出全面实施 RFC 4180 引号转义及 Excel 公式注入防御（`= + - @` 前缀安全转义）；
3. **权限双重防御**：
   - 前端层：根据 `CurrentUser.IsAdmin` 自适应隐藏受控入口；
   - 领域层：核心危险操作前置 `CurrentUser.EnsureAdmin("彻底删除资产")` 抛出 `UnauthorizedAccessException`，双重拦截非法越权。
