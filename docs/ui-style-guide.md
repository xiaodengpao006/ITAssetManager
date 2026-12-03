# 界面视觉与交互设计规范（UI Style Guide）

> 适用范围：`ITAssetManager.Wpf`（WPF 现代企业版）。
> 本文件为全系统界面设计、样式扩展与重构的权威准则，所有新增或改造的窗口、控件、配色及排版均须严格遵守。

---

## 1. 文字极致清晰度规范 (Crystal Clear Typography)

在标准 1080p（96 DPI）及各类 Windows 缩放屏幕上，小字号（12-14px）中文字体容易因反锯齿算法不当产生发虚、发灰及笔画粘连。本系统建立如下强制排版规范：

### 1.1 原生 ClearType 字体链路优先
- **WPF 桌面控件字体链**：以带有 Windows 硬件 Delta Hinting 物理指令的原生字体为第一优选：
  ```
  Microsoft YaHei UI, Microsoft YaHei, Segoe UI, Alibaba PuHuiTi 3.0, SimSun, SimHei
  ```
- **核心原理**：`Microsoft YaHei UI` 专为 Windows 界面点阵微调设计，在 12px、13px、14px 等密集小字号下笔画间距清晰，边缘黑白分明，不会产生粗重粘连。

### 1.2 强制 Display 模式与像素捕捉
所有核心展示控件（包括 `DataGrid`、`DataGridCell`、`CellText`、`TextBlock`）必须统一应用以下文字渲染属性：
```xaml
TextOptions.TextFormattingMode="Display"
TextOptions.TextRenderingMode="ClearType"
RenderOptions.ClearTypeHint="Enabled"
SnapsToDevicePixels="True"
UseLayoutRounding="True"
```
- `TextFormattingMode="Display"`：强制字形度量贴合整数物理像素栅格，彻底告别 Ideal 模式在小字号下的亚像素模糊；
- `ClearTypeHint="Enabled"`：保障子视觉树在各种嵌套容器中稳定启用 LCD RGB 亚像素渲染。

### 1.3 消除离屏透明度动画对 ClearType 的降级
- **禁止在 DataGridRow 上使用 Opacity 动画**：
  - WPF 当元素正在执行 `DoubleAnimation Storyboard.TargetProperty="Opacity"` 时，系统会把视觉树渲染到一个离屏 Alpha 位图，**临时降级关闭 ClearType 亚像素渲染并回退为灰度抗锯齿**，导致鼠标选行时整行文字发虚变钝；
  - 选中状态必须使用纯属性触发器（`Trigger Property="IsSelected"`）瞬时切换背景画刷，杜绝中间 Alpha 层。

### 1.4 图表字体物理隔离体系
- 图表引擎（ScottPlot / SkiaSharp）无法使用 Windows ClearType，必须依赖嵌入式矢量字体文件；
- 内置的 `AlibabaPuHuiTi-3-65-Medium.ttf` 专供 `CjkFontResolver.ChartFontName` 解析，杜绝图表方块乱码；
- 严禁将普惠体（尤其是 65-Medium 粗体）直接设置为 WPF 界面第一优选字体，避免桌面常规文本因笔画过重而模糊。

---

## 2. 去 AI 化与工业级设计准则 (De-AI & Industrial Standards)

为消除粗糙的 AI 模板感与原型 DEMO 痕迹，树立严谨可靠的企业级生产风貌，系统执行以下原则：

### 2.1 全面移除消费级 Emoji
- **禁止堆砌 Emoji**：侧边栏导航、TabHeader、KPI 卡片、状态提示文案一律禁止使用 💻 💿 📡 🛠️ ⚙️ 🖥️ ⚖️ 🛡️ 💡 ⚠ 等消费级 emoji 图标；
- **规范矢量图标**：统一使用 WPF 矢量 `<Path Data="{StaticResource Icon...}" />` 呈现视觉焦点，图标尺寸统一（侧边栏 16×16，工具栏 12×12）；
- 侧边栏星标收藏仅使用标准字形 `☆`（未收藏）与 `★`（已收藏）。

### 2.2 规范企业级业务术语（去除原型与开发标注）
- 界面提示文字严禁出现“对标 Snipe-IT / GLPI”、“Uptime Kuma 风格”、“实时心跳药丸”、“太棒了！”、“ClosedXML 导出”等原型或依赖库标注；
- 统一采用正规工业标准术语：
  - “电脑终端台账”
  - “软件全景与合规审计”
  - “服务连通性监控”
  - “网络扫描探测清点”
  - “支持导出专业 Excel 报表”

### 2.3 品牌与视觉统一
- 软件主标题统一为 **“IT 资产管理系统”**，登录页副标题为 **“企业级 IT 资产全生命周期管理平台”**；
- 严禁使用带有个人或实验性质的随意命名。

---

## 3. 颜色主题体系（企业科技蓝）

系统采用 Slate / Blue 高对比企业级现代深色调，主要颜色令牌（Token）定义于 `Themes/ThemeCyberDark.xaml`：

| 语义层级 | 颜色代码 | 用途说明 |
|---|---|---|
| **WindowBg** | `#0B0F19` | 窗口底层底色（深邃极黑） |
| **SidebarBg** | `#070A10` | 侧边栏背景（纯黑曜石） |
| **SurfaceCard** | `#131B2E` | 业务卡片、表格表面底色（暗夜高阶蓝灰） |
| **SurfaceHover** | `#1E293B` | 悬停状态底色（Slate 800） |
| **SurfaceActive** | `#334155` | 激活 / 按压强化层（Slate 700） |
| **Border** | `#232F48` | 1px 容器边框色（深邃暗蓝） |
| **Primary** | `#3B82F6` | **企业科技蓝主色**（Blue 500） |
| **PrimaryHover** | `#60A5FA` | 主色悬停（Blue 400） |
| **SelectionBg** | `#1E3A5F` | 表格选中行背景色（沉稳科技蓝底） |
| **SelectionFg** | `#93C5FD` | 表格选中行文字高亮（Blue 300） |
| **StatusInUse** | `#10B981` | 语义状态绿色：仅用于「在用/正常」状态胶囊 |
| **SemanticWarning** | `#FBBF24` | 语义状态橙黄：用于「维修/预警/待处理」 |
| **SemanticDanger** | `#F87171` | 语义状态珊瑚红：用于「超配违规/高危风险/报废」 |

---

## 4. 侧边栏五大业务域与收藏交互规范

侧边栏采用固定宽度（220px），统一收拢为 **置顶收藏区 + 五大业务域**：

```
[常用功能] (panelFavorites，可展开折叠，支持鼠标拖拽自由排序)
  ├── 置顶功能 1 (☆/★)
  └── 置顶功能 2 (☆/★)
[硬件资产] (panelHardware)
  ├── 电脑终端台账 (ledger)
  ├── 网络设备与外设 (networkDevices)
  └── 资产回收站 (recycleBin - 管理员)
[软件与授权] (panelSoftware)
  └── 软件全景与合规审计 (globalSoftware)
[自动发现与清点] (panelDiscovery)
  ├── 网络扫描探测清点 (discovery)
  ├── Agent 采集控制台 (agentConsole)
  └── 周期资产盘点 (inventory)
[运维服务] (panelOps)
  ├── 综合分析大盘 (dashboard)
  ├── 维修工单 (workOrder)
  ├── IT 运维门户导航 (opsNavigation)
  ├── 服务连通性监控 (serviceMonitor)
  └── IT 运维知识库 (knowledgeBase)
[系统管理] (panelSystem)
  ├── 数据字典维护 (dictManager - 管理员)
  ├── 系统用户与权限 (userManagement - 管理员)
  ├── 批量导入 (import - 管理员)
  ├── 变更履历 (logHistory)
  ├── 二维码标签 (qrCode)
  └── 设备转移 (transfer)
```

- **持久化机制**：各分组的展开/折叠状态以及置顶收藏的顺序，均独立序列化至 `%LOCALAPPDATA%\ITAssetManager\sidebar-{username}.json`；
- **权限感知**：管理员专属模块自动绑定 `Visibility="{Binding IsAdmin, Converter={StaticResource BoolToVis}}"`，普通用户登录时无感隐藏。

---

## 5. 按钮与操作组件规范

1. **按钮文字自解释**：
   - 所有按钮优先采用 `Content="功能描述"`，避免在按钮内部嵌入杂乱图标；
   - 主操作采用 `PrimaryButton`（企业蓝高亮），辅助操作采用 `SecondaryButton`，危险操作采用 `ContextBarDangerButton`（红色边框与文字）；
2. **状态联动控制**：
   - 表格上方快捷操作按钮（如「编辑设备」「变更履历」「设备转移」「二维码标签」）未选中行时统一置灰禁用，选中行后瞬时点亮；
3. **表格交互规范**：
   - 主表格必须支持双击行穿透查看档案卡片；
   - 表格列宽必须支持自适应与手动拖拽调节，并持久化列宽偏好至本地设置。
