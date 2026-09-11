# 界面规范（UI Style Guide）

> 适用：ITAssetManager.Wpf（WPF 版）。所有窗口的视觉规范以本文件为准，新增/修改界面时请遵守。

## 1. 按钮规范

### 1.1 核心原则：按钮一律纯文字，不使用图标

- 所有按钮用 `Content="文字"` 表示，**禁止**在按钮内部放 `<Path>` 图标。
- 文字内容必须自解释（如「开始采集」「导出 CSV」「恢复设备」），不再用图标传达含义。
- 例外：非按钮的装饰性元素可保留小图标，包括：
  - 品牌 Logo（`IconBox`：登录页 + 主界面侧边栏）
  - 表头排序箭头（`IconChevronUpSmall` / `IconChevronDownSmall`）
  - CheckBox 勾选标记（`IconCheckCircle`）
  - 台账比对列的状态小圆标（`IconCircle` / `IconAlert` / `IconPlusCircle` / `IconXCircle`）
  - AD 域同步树的文件夹/计算机小图标（`IconFolder` / `IconServer`）
  - 搜索输入框左侧的放大镜标记（`IconSearch`）

### 1.2 按钮层级与默认样式（App.xaml）

| 样式 | 字号 | 内边距 | 用途 |
|---|---|---|---|
| `PrimaryButton` | FontSizeBody，SemiBold | 16,8 | 主操作（新增/确认/导入），居中 |
| `SecondaryButton` | FontSizeBody | **12,7（样式默认）** | 次要操作；未单独指定内边距时统一用默认 |
| `ContextBarButton` | FontSizeBody | 10,6 | 上下文命令栏 / 工具栏按钮 |
| `ContextBarDangerButton` | FontSizeBody | 10,6 | 危险操作（报废/删除），文字红色 |
| `SidebarButton` | FontSizeBody | 14,9 | 侧边栏导航项，左对齐 |
| `SidebarGroupHeader` | FontSizeTiny，SemiBold | 14,7 | 侧边栏分组折叠头（▾/▸） |
| `SidebarStarButton` | FontSizeSmall | 6,8 | 侧边栏收藏星标（☆/★） |
| `DropMenuItem`（资产收集窗口局部） | FontSizeBody | 10,6 | 下拉菜单项，整宽左对齐 |

### 1.3 细则

- **英雄按钮**（窗口内最核心动作，如资产收集的「开始采集」）可用更大的 `Padding 18,8` + FontSizeMedium 突出；一个窗口只允许一个英雄按钮，其余按钮一律用上表默认。
- 按钮文字不需要图标时，直接 `Content="…"` 即可；文字继承按钮样式的字号与前景色，**不要**再单独给 TextBlock 设 FontSize/Foreground（除非有明确的强调需求）。
- 固定宽度按钮（如 `Width="110" Height="36"`）需保证文字 + 内边距 ≤ 宽度，中文按约 13px/字（FontSizeBody）估算，例如「恢复设备」4 字 ≈ 52px，配 110px 宽安全。
- 需要动态改文字时保留命名 TextBlock 作为 Content（如 `txtLoginLabel`、`txtCheckAll`），不要用 Content 属性绑定字符串。

## 2. 图标库（Themes/Icons.xaml）

- 图标库**只保留仍在使用的图标**（当前 12 个），移除后不能再在 XAML 中引用。
- 新增按钮**禁止新增图标**；如确需新图标（如非按钮装饰），在 Icons.xaml 追加并在本文件登记用途。
- `IconPath` 样式（Stroke 继承按钮前景色）保留，仅给非按钮装饰使用。

## 3. 主界面侧边栏规范

- 侧边栏固定宽度 220px，不提供窄栏折叠（已随去图标移除）。
- 导航按分组收纳：**收藏 / 资产数据 / 运维管理 / 系统管理**。分组头可点击折叠（▾ 展开 / ▸ 折叠），折叠状态按登录账号持久化到
  `%LOCALAPPDATA%\ITAssetManager\sidebar-{用户名}.json`。
- 每个导航项右侧带星标（☆ 收藏 / ★ 已收藏），收藏项置顶到「收藏」分组；收藏顺序**按住拖动**可调整。
- 新功能入口加入侧边栏时：
  1. 在对应分组 `panel{组名}` 内按统一模板加一行 `<Grid>`（导航按钮 + 星标按钮）；
  2. 在 `MainWindow.xaml.cs` 的 `NavCatalog` 登记 `tag → (显示名, 提示, 是否仅管理员)`；
  3. 管理员功能在 Grid 上加 `Visibility="{Binding IsAdmin, Converter={StaticResource BoolToVis}}"`。

## 4. 表格与对齐

- 结果/明细表格列宽：数据加载完成后自动按内容自适应（60~380 像素限幅，见 `AutoFitResultColumns`），用户仍可手动拖拽；长文本列加 `TextTrimming=CharacterEllipsis` + `ToolTip` 显示完整值。
- 表单卡片内的标签统一左对齐 + 固定宽度（如 76px），使输入框左边垂直对齐。
- 单元格文字统一左对齐（勾选列除外）；不要混合左右对齐造成视觉错乱。

## 5. 窗口状态记忆

- 资产收集等常开窗口：关闭时保存位置/大小到设置 JSON，下次打开还原；保存前做屏幕可见性校验，防止外接屏拔除后窗口"消失"。
