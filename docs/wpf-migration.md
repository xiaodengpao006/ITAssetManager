# WinForms → WPF 迁移计划

> 目标：把 ITAssetManager 的 UI 层从 WinForms（SunnyUI）迁移到 WPF，
> 数据访问层（Models / Repositories / Services / Utils）**原样复用**，不做重复实现。

## 1. 代码分层现状

| 层 | WinForms 依赖 | 迁移方式 |
|---|---|---|
| `Models (数据模型层)` | 无（仅 Program.cs 是 WinForms 入口，不共享） | **原样复用** |
| `Repositories (数据访问层)` | 无 | **原样复用** |
| `Services (服务层)` | 无（WMI 采集，System.Management） | **原样复用** |
| `Utils (工具层)` | 无 | **原样复用** |
| `Core (核心层)` / `CurrentUser.cs` | 无 | **原样复用** |
| `Views (视图层)/AssetConstants.cs` | 无 | **原样复用** |
| `Views` 其余全部窗体 | SunnyUI + WinForms 控件 | **逐一重写为 WPF 窗口** |
| `UITheme.cs` / `SidebarNav.cs` / `Program.cs` | 强依赖 | 不迁移（WPF 用自己的主题与导航） |

WPF 项目 `ITAssetManager.Wpf` 通过 **链接文件** 复用共享层（同一份源码，两个程序集），
避免复制粘贴造成分叉。共享层改一处，两个项目同时生效。

## 2. 迁移进度

| # | 模块 | WinForms 窗体 | WPF 状态 |
|---|---|---|---|
| 1 | 登录 | FormLogin | ✅ 已转换（LoginWindow） |
| 2 | 主界面（台账/KPI/筛选/搜索） | Form1 | ✅ 已转换（MainWindow，**MVVM 化**：MainViewModel + CommunityToolkit.Mvvm，KPI/筛选/右键菜单/详情抽屉全命令驱动，code-behind 仅 13 行） |
| 3 | 新增/编辑资产 | FormAssetEdit | ✅ 已转换（AssetEditWindow，**MVVM 结构**：CommunityToolkit.Mvvm + 双向绑定 + RelayCommand） |
| 4 | 图表分析 | FormDashboard | ✅ 已转换（DashboardWindow，ScottPlot 5） |
| 5 | 网络设备清单 | FormNetworkDevices | ✅ 已转换（NetworkDevicesWindow：楼层筛选/汇总/双击编辑/导出CSV） |
| 6 | 资产收集（WMI） | FormAssetDiscovery | ✅ 已转换（AssetDiscoveryWindow：并发采集/取消/台账比对/导入/导出CSV+Excel） |
| 7 | 盘点中心 | FormInventory | ✅ 已转换（InventoryWindow：扫码/盘盈/高亮/右键修正/导出CSV + 进度条 + 仅看待盘点筛选） |
| 8 | 设备转移 | FormTransfer | ✅ 已转换（TransferWindow） |
| 9 | 维修工单 | FormWorkOrder | ✅ 已转换（WorkOrderWindow） |
| 10 | 知识库 | FormKnowledgeBase | ✅ 已转换（KnowledgeBaseWindow + 相似工单智能推荐） |
| 11 | 回收站 | FormRecycleBin | ✅ 已转换（RecycleBinWindow） |
| 12 | 字典维护 | FormDictManager | ✅ 已转换（DictManagerWindow：新增/重命名/删除/启用停用/一键同步/搜索） |
| 13 | 用户管理 | FormUserManagement | ✅ 已转换（UserManagementWindow：创建/重置密码/删除） |
| 14 | 修改密码 | FormChangePassword | ✅ 已转换（ChangePasswordWindow） |
| 15 | 变更履历 | FormLogHistory | ✅ 已转换（LogHistoryWindow） |
| 16 | 批量导入（CSV） | FormImport | ✅ 已转换（ImportWindow：模板下载/CSV解析预览/重复跳过/字典校验） |
| 17 | 二维码标签 | FormQrCode | ✅ 已转换（QrCodeWindow） |
| 18 | 软件清单 | FormSoftwareList | ✅ 已转换（SoftwareListWindow，从资产收集右键打开） |
| 19 | 主窗体右键操作/导出 | Form1 内联 | ✅ 右键菜单已补全（编辑/复制/履历/转移/标签/报废/删除） |

> ✅ **全部 19 个模块迁移完成！** 剩余工作：实际使用验证、旧 WinForms 项目归档（见 §6）。

## 3. WPF 项目结构

```
ITAssetManager.Wpf/
├── ITAssetManager.Wpf.csproj   ← 链接共享层 + WPF 专属文件
├── App.config                  ← 与 WinForms 相同的加密连接串
├── App.xaml / App.xaml.cs      ← 入口：数据库初始化 → 登录 → 主窗口（含 --init-db 模式）
├── App.xaml                    ← 全局资源：主题色 / 控件样式 / 值转换器（BoolToVis / StatusToBrush）
├── Converters/                 ← IValueConverter：BoolToVisibility、StatusToBrush（状态→颜色）
├── ViewModels/                 ← MVVM：MainViewModel（主界面 KPI/筛选/右键菜单/详情抽屉）、AssetEditViewModel（新增/编辑资产）、UiModels（FieldItem/LogEntryInfo/KpiSegment）
├── LoginWindow.xaml(.cs)       ← 登录
├── MainWindow.xaml(.cs)        ← 主界面（KPI 绑定 + 右键菜单 + 侧边导航）
├── AssetEditWindow.xaml(.cs)   ← 新增/编辑资产（MVVM 示范：双向绑定 + RelayCommand）
├── WorkOrderWindow.xaml(.cs)   ← 维修工单登记
├── KnowledgeBaseWindow.xaml(.cs) ← 故障知识库（搜索/详情/删除/跳转报修/相似工单推荐）
├── InventoryWindow.xaml(.cs)   ← 盘点中心（扫码/盘盈/归档/右键修正/导出CSV）
├── InputDialog.xaml(.cs)       ← 通用输入框（替代 WinForms InputBox）
├── DictManagerWindow.xaml(.cs) ← 字典维护
├── UserManagementWindow.xaml(.cs) ← 用户管理（Admin 专属）
├── NetworkDevicesWindow.xaml(.cs) ← 网络设备清单
├── AssetDiscoveryWindow.xaml(.cs) ← 资产收集（WMI 并发采集 + 导出）
├── ImportWindow.xaml(.cs)       ← CSV 批量导入
├── ChangePasswordWindow.xaml(.cs) ← 修改密码
├── SoftwareListWindow.xaml(.cs) ← 软件清单弹窗
├── Utils/TextSimilarity.cs     ← 中文 bigram 相似度算法（知识库推荐用）
└── Shared/                     ← (链接文件，实际源码在 ITAssetManager/ 下)
```

已保留的能力（与 WinForms 版一致）：
- 启动自动建库建表（`DatabaseInitializer`，含 `--init-db` 命令行模式）
- `DbConnStr.local.txt` 外部连接串覆盖
- 全异步数据访问（`SqlHelper` + 仓储层）

## 4. 已决策项

- **图表库**：已选 **ScottPlot 5**（稳定、活跃维护、MIT、原生 WPF 控件），DashboardWindow 已接入。
  选型对比：LiveCharts2 仍处 RC 且大数据量性能不佳；OxyPlot 维护较慢。
- **主题**：WinForms 版用 SunnyUI 3.9.8。WPF 版用自带样式资源（`App.xaml`），
  颜色沿用原主题（深绿 #0E4E3B 主色）。
- **表格**：DataGridView → WPF `DataGrid`（列宽/排序记忆可复用 `GridSettings` 的 JSON 存储模型）。

## 5. MVVM 演进（AssetEditWindow 为示范）

AssetEditWindow 已按 MVVM 结构改造，作为后续模块的范式（主界面 MainWindow 亦已完成同等改造，是当前最完整的 MVVM 范例，见 `WINFORMS_TO_WPF_LEARNING_GUIDE.md` §3.6）：
- **View**：`AssetEditWindow.xaml(.cs)` — 只剩 DataContext 注入 + RequestClose 订阅，无业务代码
- **ViewModel**：`ViewModels/AssetEditViewModel.cs` — `[ObservableProperty]` 双向绑定全部表单字段，`[RelayCommand]` 处理保存/取消，仓储调用与校验全在 VM
- **通知联动**：`[NotifyPropertyChangedFor(nameof(IsNetworkDevice))]` 让设备类型选择自动控制网络字段显隐
- **值转换器**：`Converters/` 全局注册（BoolToVisibility / InverseBoolToVisibility / StatusToBrush）
- **KPI 卡片**：`KpiInfo`（ObservableObject）绑定 + 通知，数据加载后界面自动刷新

## 6. 注意事项（迁移已全部完成）

- ✅ 19 个模块已全部转换为 WPF 窗口并接入侧边栏（软件清单为弹窗，从资产收集右键打开）
- ✅ 解决方案构建 0 错误；`uitest/wpf-smoke` 冒烟测试覆盖转换器/相似度/数据链路/ClosedXML 导出
- 下一步建议：实际使用验证一轮 → 确认稳定后归档 WinForms 项目（`ITAssetManager/`）

- 共享层源码改动需同时保证两个项目编译（`dotnet build ITAssetManager.slnx` 一次构建两个项目）。
- WPF 版暂不删除 WinForms 项目，迁移完成并经实际使用验证后再归档旧项目。
- WPF 窗口命名空间用 `ITAssetManager.Wpf`，共享层保持 `ITAssetManager`。
