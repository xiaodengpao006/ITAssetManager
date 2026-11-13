# Antigravity 智能体项目规则与操作安全守则 (GEMINI.md)

## 1. 核心项目信息
- **项目名称**：ITAssetManager (IT 资产管理系统)
- **技术栈**：.NET 10.0 / WPF (Windows Presentation Foundation) / C# 13
- **工作区路径**：`d:/Antigravity/ITAssetManager`
- **核心分支**：`feature/v2.0-inventory`
- **关键基线**：已通过全量 22 窗体 BAML 验证与 12 大 SPA 工作台路由测试（Tag: `0db4b70`）。

---

## 2. 🚨 强制安全红线（AI 行为安全防御，违反将导致灾难性后果）

### 规则 1：绝对禁止破坏性删除指令
- **严禁** 执行非安全或破坏性文件与目录删除命令，包括但不限于：
  - `Remove-Item -Recurse -Force`（跨级或根级递归强制删除）
  - `rmdir /s /q`、`del /f /s /q`
  - `git clean -fdx` / `git clean -fd`（直接抹除未跟踪源码）
  - `git reset --hard`（直接丢弃工作区代码）
- 若必须清理临时编译产物，必须显式限定在 `bin/`、`obj/` 目录，绝不允许通配整个项目。

### 规则 2：锁定工作区绝对边界（防跨目录误操作）
- 所有读写、分析、编译操作**必须严格限制在当前项目根目录**（`d:/Antigravity/ITAssetManager`）内。
- **严禁跨目录移动或重命名**父目录（`d:/Antigravity/`）或兄弟目录（如 `d:/Antigravity/IT工具/` 等）。
- 绝不能将其他项目的结构或文件盲目复制覆盖至本项目。

### 规则 3：重大架构改造与重构前置防护
- 在执行任何大规模界面改造、菜单重构、依赖重构前：
  1. 先执行 `git status` 确认当前状态；
  2. 若有重要代码或新特性，必须先创建保护性分支（例如 `git branch backup/xxx`）或创建快照；
  3. 严禁在工作区未备份的情况下连续执行大范围文件重写。

### 规则 4：发布与编译验证闭环
- 代码修改完成后，必须执行以下验证确保代码健康度：
  1. `dotnet build ITAssetManager.slnx` 确保 0 错误；
  2. `dotnet run --project uitest/wpf-smoke/wpf-smoke.csproj` 确保全部窗体 BAML 与 SPA 路由通过；
  3. 确保行尾采用统一 Windows CRLF 规范，避免多重换行符导致 XAML 语法异常。

---

## 3. 🎨 UI 模块统一命名规范（方案 A：二字极简体系）

为了保证全球化企业级 IT 资产运维界面的极致简洁、专业质感与极速视觉认知，**本项目全量采用「方案 A：二字极简流」；未来所有新功能、新页面、新模块的创建与重构必须严格遵守本规范**。

### 规则 1：一级分组与二级入口严格二字化
- **严禁后缀与虚词修饰**：严禁使用“XX中心”、“XX大盘”、“XX大厅”、“XX排查”、“XX评估”、“XX控制台”、“XX设施”、“XX与周边外设”等拉长视线、增加认知负担的冗余词。
- **一级分组（7大栏目）**：
  - 硬件、软件、流转、发现、运维、审计、系统（各 2 字）。
- **二级工作台入口**：
  - 原则上严格保持 **2 个汉字**（仅行业公认专有名词“回收站”允许 3 字）。
  - 标准映射：
    - `ledger` -> **终端**（计算终端与服务器主台账）
    - `networkDevices` -> **网络**（网络设备）
    - `recycleBin` -> **回收站**（资产软删除与恢复）
    - `globalSoftware` -> **授权**（全网软件与合规清单）
    - `offboarding` -> **退库**（员工离职资产退库）
    - `consumables` -> **耗材**（配件与易耗品库存）
    - `statusGovernance` -> **状态**（状态机FSM与跃迁规则）
    - `discovery` -> **扫描**（子网主动发现）
    - `agentConsole` -> **探针**（Agent 客户端采集上报）
    - `inventory` -> **盘点**（现场实物与账实核对）
    - `dashboard` -> **大盘**（多维统计度量）
    - `workOrders` -> **工单**（ITSM 故障与排障闭环）
    - `opsNavigation` / `serviceMonitor` -> **监控**（服务心跳与运维导航）
    - `knowledgeBase` -> **知识**（故障手册与知识库）
    - `usbAudit` -> **取证**（移动介质防泄密审计）
    - `anomalies` -> **预警**（风险与隐患排查）
    - `osMigration` -> **迁移**（OS 升级与兼容评估）
    - `assetReutilization` -> **盘活**（闲置调拨与利旧建议）
    - `pivot` -> **透视**（多维交叉透视）
    - `trends` -> **趋势**（月度快照与历史走势）
    - `classification` -> **分类**（CMDB 分类规则库）
    - `userManagement` -> **用户**（账号与权限分配）

### 规则 2：未来生成新功能的“四位一体”交付规范
后续无论由 AI 智能体还是开发工程师新增任何页面、工作台或工具入口，必须同时在以下 4 处完成同步：
1. **侧边栏按钮（Content）**：必须为纯粹 **2 个汉字**（动宾或名词，如“基线”、“巡检”、“拓扑”、“报表”）。
2. **页面主标头（CurrentModuleTitle）**：与侧栏名称 100% 一致（保持二字），杜绝长标题割裂。
3. **命令面板（Title）**：格式统一为 `跳转至：XX (Standard English Term)`，并补充常用同义词 `Synonyms`。
4. **悬停提示（ToolTip）**：由 ToolTip 承担业务解释职责，精确描述功能目的，限制在 25 字以内。
