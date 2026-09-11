# WinForms 转 WPF 学习指南（结合 ITAssetManager 迁移实战）

> 本指南是为你（初级 WinForms 开发者）写的。我们不谈高深理论，只讲"为什么 WinForms 那样写、WPF 为什么不一样、这次迁移代码里到底发生了什么"。
> 所有示例都来自本项目真实的迁移代码：`ITAssetManager/`（WinForms 版）→ `ITAssetManager.Wpf/`（WPF 版）。
>
> ⚠️ **写作时点说明**：本指南写于迁移进行时。迁移完成后 **WinForms 窗体源码（`Form1` 等）已从仓库移除**，`ITAssetManager/` 现为数据层类库（Models/Repositories/Services/Utils）；文中 WinForms 示例为迁移时点的真实代码，仅作对照学习，不可在当前仓库直接编译。

---

## 第 1 章 整体架构与思维转变

### 1.1 一句话概括差别

- **WinForms 是"画出来的"**：你拖控件、双击控件写事件、在代码里给控件属性赋值。
- **WPF 是"描述出来的"**：你用 XAML 把界面"描述"成一张结构图，数据自己流进控件，样式统一在资源里定义。

打个比方：
- WinForms 像**手写菜单**——每一道菜（控件）都单独写清楚（`textBox1.Text = "xxx"`）。
- WPF 像**印刷好的模板菜单**——菜品内容（数据）和排版（XAML）分开，内容变了，模板自动跟着变。

### 1.2 文件结构对比

| WinForms 项目 | WPF 项目 | 说明 |
|---|---|---|
| `Form1.cs` + `Form1.Designer.cs` + `Form1.resx` | `MainWindow.xaml` + `MainWindow.xaml.cs` | Designer.cs 消失了！界面描述全在 `.xaml` 里，`.xaml.cs` 只写逻辑 |
| 每个窗体一个 `Form` | 每个窗口一个 `Window` | 概念几乎一一对应 |
| `Program.cs`（Main 入口） | `App.xaml` + `App.xaml.cs` | WPF 的启动入口是 Application 对象 |
| 没有全局样式 | `App.xaml` 里的 `<Application.Resources>` | 全局颜色、样式、控件模板都放这里 |
| `Properties/Settings` | `App.config` | 配置概念相同 |

**本项目实际的文件对照**：

| WinForms 文件 | WPF 文件 | 状态 |
|---|---|---|
| `Views/Form1.cs`（主界面） | `ITAssetManager.Wpf/MainWindow.xaml(.cs)` | ✅ 已迁移（**MVVM 化**，见 §3.6） |
| `Views/FormLogin.cs` | `ITAssetManager.Wpf/LoginWindow.xaml(.cs)` | ✅ 已迁移 |
| `Views/FormAssetEdit.cs` | `ITAssetManager.Wpf/AssetEditWindow.xaml(.cs)` | ✅ 已迁移 |
| `Views/FormTransfer.cs` | `ITAssetManager.Wpf/TransferWindow.xaml(.cs)` | ✅ 已迁移 |
| `Views/FormDashboard.cs` | `ITAssetManager.Wpf/DashboardWindow.xaml(.cs)` | ✅ 已迁移 |
| `Views/FormQrCode.cs` | `ITAssetManager.Wpf/QrCodeWindow.xaml(.cs)` | ✅ 已迁移 |
| `Views/FormRecycleBin.cs` | `ITAssetManager.Wpf/RecycleBinWindow.xaml(.cs)` | ✅ 已迁移 |
| `Views/FormLogHistory.cs` | `ITAssetManager.Wpf/LogHistoryWindow.xaml(.cs)` | ✅ 已迁移 |
| `Models/Repositories/Services/Utils`（数据层） | **原样链接复用** | 完全 UI 无关，一份源码两个程序集 |

> ⚠️ 重点：**数据层（Repository / SqlHelper / Model）几乎不用改！** 迁移 WPF 时，真正要重写的是"界面层"。这给我们省了大量工作。

### 1.3 思维转变：从"命令式"到"声明式"

WinForms 的代码是**一步步命令**：

```csharp
// WinForms：告诉程序"怎么做"
dataGridView1.DataSource = dt;              // 把表塞进表格
txtTotal.Text = dt.Rows[0]["Total"].ToString();  // 把数字塞进标签
button1.BackColor = Color.FromArgb(14, 78, 59);  // 给按钮上色
```

WPF 的 XAML 是**描述结果**：

```xml
<!-- WPF：告诉程序"长什么样、数据从哪来" -->
<DataGrid ItemsSource="{Binding AssetList}" />
<TextBlock Text="{Binding Total}" />
<Button Style="{StaticResource PrimaryButton}" />
```

"怎么把数据显示到控件上"这件事，WPF 自己干了（这叫**数据绑定**）。你只需要声明"这个表格显示哪份数据"。

### 1.4 两种迁移路线（重要！先搞懂这个）

WPF 界面的逻辑代码有两种写法：

1. **Code-Behind 写法**（本项目目前采用）：`.xaml.cs` 里写逻辑，像 WinForms 一样用 `txtTotal.Text = ...`。**上手快，WinForms 开发者零门槛**。
2. **MVVM 写法**：逻辑搬到 ViewModel 类，XAML 只靠绑定和命令驱动。**后期维护强，但概念多**（DataContext、ICommand、INotifyPropertyChanged）。

本项目先走路线 1（快速迁移、行为 100% 复刻 WinForms），但**界面的"皮"已经换成 WPF 的 XAML**——所以你已经在使用绑定、资源、样式这些 WPF 核心能力。学完本指南后，你可以逐步把代码往 MVVM 演进（见第 5 章学习路径）。

---

## 第 2 章 概念与控件映射对照表

### 2.1 控件映射表

| WinForms | WPF | 备注 |
|---|---|---|
| `DataGridView` | `DataGrid` | 列用 `DataGridTextColumn` 定义 |
| `TextBox` | `TextBox` | 同名，但属性名有变化（WinForms `.Text` ↔ WPF `.Text` 都有） |
| `ComboBox` | `ComboBox` | 下拉数据源：`ItemsSource`（WPF） vs `DataSource`（WinForms） |
| `DateTimePicker` | `DatePicker` | WinForms 有 `Value` 属性，WPF 用 `SelectedDate` |
| `Button` | `Button` | 事件 `Click` 两边都有，但 WPF 更推荐 Command |
| `Label` | `TextBlock` | Label 在 WPF 里是"可点击文字"专用；显示文本用 TextBlock |
| `Panel` | `Grid` / `StackPanel` / `DockPanel` / `WrapPanel` | **这是 WPF 最重要的一课**，见 2.2 |
| `CheckBox` | `CheckBox` | 属性 `Checked`/`Unchecked` 变成了事件，勾选状态绑定 `IsChecked` |
| `PictureBox` | `Image` | 来源 `Source`，不是 `Image` |
| `ContextMenuStrip` | `ContextMenu` | 右键菜单，见第 3 章示例 |
| `TabControl` | `TabControl` | 概念一致 |
| `StatusStrip` | 普通 `StackPanel` + `TextBlock` | 本项目状态栏就这么做的 |
| `Timer` | `DispatcherTimer` | 注意：WinForms `Timer` 在 WPF 里不能直接用 |
| `MessageBox.Show` | `MessageBox.Show` | 基本一样，只是 WPF 版参数略有不同（`MessageBoxButton.OK`） |

### 2.2 布局容器：WinForms 开发者最容易懵的地方

WinForms 里你只有两种选择：`Panel`（手动摆放）和 `TableLayoutPanel`（格子摆放）。

WPF 里布局是**分层嵌套**的，每个容器有明确分工：

| 容器 | 一句话理解 | 本项目用法 |
|---|---|---|
| `Grid` | **格子布局**，划行划列，元素放指定格 | 主界面左侧导航 + 右侧主区域；表单两列排布 |
| `StackPanel` | **排队布局**，从上往下（或从左往右）排 | 侧边栏按钮一个接一个；KPI 卡片里的数字叠在标题下面 |
| `DockPanel` | **贴边布局**，停靠在上/下/左/右 | 侧边栏：标题贴顶、退出按钮贴底、导航占中间 |
| `UniformGrid` | **等分网格**，自动均分 | 6 张 KPI 卡片一行排开 |
| `WrapPanel` | **流式布局**，放不下自动换行 | （本项目中暂未用） |

**本项目主界面的布局结构**（`MainWindow.xaml` 最外层）：

```xml
<Grid>                              <!-- 最外层大格子：左右两列 -->
    <Grid.ColumnDefinitions>
        <ColumnDefinition Width="200" />   <!-- 左：侧边栏，固定 200 宽 -->
        <ColumnDefinition Width="*" />     <!-- 右：主区域，占满剩余 -->
    </Grid.ColumnDefinitions>

    <Border Grid.Column="0">...侧边栏...</Border>   <!-- 放进第 0 列 -->

    <Grid Grid.Column="1">              <!-- 右边又是一个 Grid：4 行 -->
        <Grid.RowDefinitions>
            <RowDefinition Height="Auto" />  <!-- KPI 卡片（按内容高度） -->
            <RowDefinition Height="Auto" />  <!-- 筛选行 -->
            <RowDefinition Height="*" />     <!-- 表格（占满剩余） -->
            <RowDefinition Height="Auto" />  <!-- 状态栏 -->
        </Grid.RowDefinitions>
        ...
    </Grid>
</Grid>
```

关键认知：
- `Width="*"` 表示"分掉剩余空间"，`Height="Auto"` 表示"按内容撑开"。
- 控件用 `Grid.Column="1"` / `Grid.Row="2"` 指定自己坐在哪个格子。没写的默认是第 0 行第 0 列。

### 2.3 UI 操作映射表

| WinForms 习惯 | WPF 的做法 | 本项目示例 |
|---|---|---|
| `dataGridView1.DataSource = dt` | `DataGrid.ItemsSource = list` | `dgvAssets.ItemsSource = list;` |
| `comboBox1.DataSource = arr` | `ComboBox.ItemsSource = arr` | `cmbSite.ItemsSource = await LoadOptionsAsync(...)` |
| `textBox1.Text = asset.OwnerName` | `Text="{Binding OwnerName}"`（声明式） | DataGrid 列绑定 |
| `button1.Enabled = false` | `IsEnabled`（同名）或绑定 `IsEnabled` | `btnSave.IsEnabled = false;`（防重复提交） |
| `panel1.Visible = false` | `Visibility="Collapsed"` 或绑定 | `grpNetwork.Visibility = Visibility.Collapsed` |
| `colorDialog` 改色 | 颜色在 XAML 资源里定义 | App.xaml 里的 `SolidColorBrush` |
| 手动写 `foreach` 加行 | 绑定集合 + 自动刷新 | `ObservableCollection`（见第 4 章） |

### 2.4 事件处理映射表

| WinForms | WPF | 说明 |
|---|---|---|
| `button1.Click += ...` / 双击生成 | `Click="BtnLogin_Click"` | XAML 里直接挂，或者代码里 `+=`，都能用 |
| `KeyPress` / `KeyDown` | `KeyDown`（`e.Key == Key.Enter`） | 本项目登录框回车登录就这么写的 |
| `CellDoubleClick` | `MouseDoubleClick="DgvAssets_MouseDoubleClick"` | DataGrid 上没有 CellDoubleClick，用鼠标事件 |
| `SelectionChanged` | `SelectionChanged` | 同名，比如 `cmbType.SelectionChanged` |
| 事件里改界面 | 推荐用 `ICommand` + `CommandParameter` | 这是 MVVM 的核心，第 5 章学习路径会提到 |

> 记住：WPF 里**事件仍然存在、仍然能用**（本项目大量用）。只是当你想把逻辑从界面里剥离出来时，才改用 Command。

### 2.5 界面美化映射表

| WinForms 做法 | WPF 做法 | 本项目位置 |
|---|---|---|
| 每个控件单独设 `BackColor` / `ForeColor` | **全局资源**：`<SolidColorBrush x:Key="...">` | `App.xaml` |
| 每个按钮单独调样式 | **Style**：`<Style x:Key="PrimaryButton" TargetType="Button">` | `App.xaml` |
| 按钮圆角需要画图片/自绘 | **ControlTemplate**：重画控件外壳 | `App.xaml` 里 `SidebarButton` / `PrimaryButton` |
| 阴影效果（第三方控件） | `DropShadowEffect`（内置） | `App.xaml` 的 `KpiCard` |
| 鼠标悬停变色（写事件） | **Trigger**：`<Trigger Property="IsMouseOver" Value="True">` | 按钮样式里的 `ControlTemplate.Triggers` |

**本项目 App.xaml 的"主题色 + 样式"结构**（这是 WPF 最爽的地方）：

```xml
<Application.Resources>
    <!-- ① 颜色：定义一次 -->
    <Color x:Key="PrimaryColor">#0E4E3B</Color>
    <SolidColorBrush x:Key="PrimaryBrush" Color="{StaticResource PrimaryColor}" />

    <!-- ② 按钮样式：定义一次，处处复用 -->
    <Style x:Key="PrimaryButton" TargetType="Button">
        <Setter Property="Foreground" Value="White" />
        <Setter Property="Background" Value="{StaticResource PrimaryBrush}" />
        ...
    </Style>
</Application.Resources>
```

然后在任何窗口里用一行引用：

```xml
<Button Content="🔍 搜索" Style="{StaticResource PrimaryButton}" />
```

**这就是"界面美化"的 WPF 终极形态**：改主题 = 改一处资源，全应用跟着变。WinForms 里你要改 50 个按钮颜色就得改 50 处。

---

## 第 3 章 关键模块"修改前 vs 修改后"代码对比

### 3.1 表格绑定：DataGridView 手动填列 vs DataGrid 声明式列

**【修改前 - WinForms】**

```csharp
// Form1.cs 加载资产表格
DataTable dt = await _assetRepository.GetFilteredAssetListAsync(...);
dataGridView1.DataSource = dt;

// Designer.cs 里还要手动配置每一列（这是设计器自动生成的）
this.dataGridView1.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "资产编号", DataPropertyName = "SW_No" });
this.dataGridView1.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "姓名", DataPropertyName = "Owner_Chinese_Name" });
// ...20 列
```

**【修改后 - WPF】**

```xml
<!-- MainWindow.xaml -->
<DataGrid x:Name="dgvAssets" AutoGenerateColumns="False" IsReadOnly="True"
          SelectionMode="Single" SelectionUnit="FullRow"
          MouseDoubleClick="DgvAssets_MouseDoubleClick">
    <DataGrid.Columns>
        <DataGridTextColumn Header="资产编号" Binding="{Binding SwNo}" Width="110" />
        <DataGridTextColumn Header="姓名" Binding="{Binding OwnerName}" Width="80" />
        <DataGridTextColumn Header="状态" Binding="{Binding Status}" Width="70" />
        <!-- 其余列同理 -->
    </DataGrid.Columns>
</DataGrid>
```

```csharp
// MainWindow.xaml.cs：只需要一行
dgvAssets.ItemsSource = list;   // list 是 List<Asset>
```

**【为什么 WinForms 这么写？】** WinForms 的 DataGridView 把"界面"和"数据"搅在一起：先有 DataTable（数据库的行列），再把它整个塞给控件，列配置由设计器生成代码。

**【为什么 WPF 这么写？】** WPF 的 DataGrid 只认**对象集合**（`List<Asset>`），列配置写在 XAML 里声明"这一列显示对象的哪个属性"。`Binding="{Binding SwNo}"` 就是"显示 Asset 对象的 SwNo 属性"。

**【底层机制】** `ItemsSource` 赋一个集合 → WPF 为每个对象生成一行 → 每行把对象设为该行的 **DataContext** → 每个单元格按 `Binding` 的路径去 DataContext 上取属性值。这就是"绑定"的工作方式：**控件不主动拿数据，数据通过 DataContext 流进来**。

### 3.2 异步加载：加载中别卡界面

**【修改前 - WinForms】**（WinForms 时代常见的糟糕写法，或使用 BeginInvoke）

```csharp
// WinForms：同步查库，界面冻结几秒
DataTable dt = _assetRepository.GetAssetList();  // 假想的同步方法
dataGridView1.DataSource = dt;                    // 卡顿结束才恢复
```

**【修改后 - WPF】**

```csharp
private async void Window_Loaded(object sender, RoutedEventArgs e)
{
    await LoadDashboardAsync();   // 异步加载 KPI
    await LoadAssetsAsync();      // 异步加载表格
}

private async Task LoadAssetsAsync()
{
    int version = ++_loadVersion;   // 版本号防旧数据覆盖新数据
    try
    {
        List<Asset> list = await _assetRepository.GetFilteredAssetListAsync(...);
        if (version != _loadVersion) return;  // 过期结果直接丢弃
        dgvAssets.ItemsSource = list;
    }
    catch (Exception ex) { ... }
}
```

**【为什么 WPF 这样写？】**
- `async/await` 在 WPF 里**天然可用且安全**：`await` 之前的代码跑在 UI 线程，`await` 之后的代码**自动回到 UI 线程**（WPF 有个 SynchronizationContext 保证这一点）。
- 所以你可以放心地 `await 查库`，界面不冻结，查完回来直接改控件，**不需要 WinForms 里那套 `Invoke`/`BeginInvoke` 的麻烦**。

**【版本号 `_loadVersion` 是什么？】** 用户快速切换筛选时，可能前一个查询还没返回、后一个又发出去了。谁先返回不一定。加版本号：每次加载 `version++`，返回时如果版本对不上（说明期间又发起了新查询），就直接丢弃旧结果——**这是防"过期数据覆盖新界面"的经典技巧**，和 WPF 无关，但迁移中值得学会。

### 3.3 右键菜单：ContextMenuStrip vs ContextMenu

**【修改前 - WinForms】**

```csharp
// Designer.cs 里（或代码里）：
ContextMenuStrip contextMenuStrip1 = new ContextMenuStrip();
contextMenuStrip1.Items.Add("编辑此设备", null, MiEdit_Click);
contextMenuStrip1.Items.Add("一键报废", null, MiRetire_Click);
contextMenuStrip1.Items.Add(new ToolStripSeparator());
contextMenuStrip1.Items.Add("删除此设备", null, MiDelete_Click);
dataGridView1.ContextMenuStrip = contextMenuStrip1;
```

**【修改后 - WPF】**

```xml
<!-- MainWindow.xaml：写在 DataGrid 标签内部 -->
<DataGrid.ContextMenu>
    <ContextMenu>
        <MenuItem x:Name="miEdit" Header="✏️ 编辑此设备" Click="MiEdit_Click" />
        <MenuItem Header="📋 复制设备信息" Click="MiCopy_Click" />
        <MenuItem Header="📜 查看变更履历" Click="MiLogHistory_Click" />
        <MenuItem Header="🔄 办理设备转移" Click="MiTransfer_Click" />
        <MenuItem Header="🏷️ 打印导出资产标签" Click="MiQrCode_Click" />
        <Separator />
        <MenuItem x:Name="miRetire" Header="📉 一键报废" Click="MiRetire_Click" />
        <MenuItem x:Name="miDelete" Header="🗑️ 删除此设备" Click="MiDelete_Click" />
    </ContextMenu>
</DataGrid.ContextMenu>
```

```csharp
// MainWindow.xaml.cs：事件处理和 WinForms 几乎一样
private async void MiRetire_Click(object sender, RoutedEventArgs e)
{
    Asset? asset = SelectedAsset();          // 取当前选中行
    if (asset == null) return;

    if (MessageBox.Show($"确定要报废【{asset.SwNo}】吗？", "报废确认",
        MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
        return;

    int rows = await SqlHelper.ExecuteNonQueryAsync(
        $"UPDATE Assets_Master SET STATUS = '{AssetStatus.Retired}' WHERE SW_No = @swNo",
        new SqlParameter("@swNo", asset.SwNo));
    ...
}
```

**【关键点】**
- XAML 里声明菜单项，`Header` 就是显示文字，`Click` 挂事件——和 WinForms 的 `Click` 手感一样。
- **选中行怎么拿？** `dgvAssets.SelectedItem is Asset asset` —— `SelectedItem` 就是当前选中行的数据对象，直接强转成 `Asset`。WinForms 里是 `dataGridView1.CurrentRow.DataBoundItem`，WPF 简单得多。
- 有个小坑：WinForms 的 `ToolStripSeparator` 对应 WPF 的 `<Separator />`。

### 3.4 表单提交：弹窗 + 防重复提交 + 返回值

**【修改前 - WinForms】**

```csharp
// FormAssetEdit 保存按钮
private void btnSave_Click(object sender, EventArgs e)
{
    btnSave.Enabled = false;                    // 防连点
    try
    {
        bool success = _assetRepository.AddAsset(...);   // 同步
        if (success) { MessageBox.Show("保存成功！"); DialogResult = DialogResult.OK; Close(); }
    }
    finally { btnSave.Enabled = true; }
}

// 调用方（Form1）
FormAssetEdit frm = new FormAssetEdit();
if (frm.ShowDialog() == DialogResult.OK) { LoadData(); }   // 保存成功后刷新
```

**【修改后 - WPF】**

```csharp
// AssetEditWindow.xaml.cs
private async void BtnSave_Click(object sender, RoutedEventArgs e)
{
    btnSave.IsEnabled = false;                  // 防连点（属性名变了！Enabled→IsEnabled）
    try
    {
        Asset newAsset = new Asset { SwNo = txtSWNo.Text.Trim(), ... };

        bool success = _editSwNo == null
            ? await _assetRepository.AddAssetAsync(newAsset, CurrentUser.RealName ?? "IT管理员")
            : await _assetRepository.UpdateAssetAsync(newAsset, logDetails, ...);

        if (success)
        {
            MessageBox.Show("保存成功！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
            DialogResult = true;                // 和 WinForms 一样
            Close();
        }
    }
    catch (Exception ex)
    {
        MessageBox.Show("保存失败：" + ex.Message, "系统错误",
            MessageBoxButton.OK, MessageBoxImage.Error);
    }
    finally { btnSave.IsEnabled = true; }
}

// 调用方（MainWindow）—— 几乎和 WinForms 一模一样
private async void BtnAddAsset_Click(object sender, RoutedEventArgs e)
{
    AssetEditWindow addWin = new AssetEditWindow();
    if (addWin.ShowDialog() == true)    // 注意：WPF 里是 == true（bool?），WinForms 是 == DialogResult.OK
        await ReloadAsync();
}
```

**【几个容易踩的坑（重点！）】**

1. **`Enabled` → `IsEnabled`**：WinForms 叫 `Enabled`，WPF 叫 `IsEnabled`。
2. **`DialogResult` 类型不同**：WinForms 是 `DialogResult.OK`，WPF 是 `bool?`（`true`/`false`/`null`）。所以判断写 `if (win.ShowDialog() == true)`。
3. **`Window` 没有 `Visible`**：WPF 用 `Show()` / `Hide()` / `ShowDialog()`，隐藏用 `Visibility`。
4. **模态窗口必须 `ShowDialog()`**：WPF 的 `ShowDialog()` 返回 `bool?`，只有 `DialogResult = true` 才返回 `true`。

### 3.5 界面美化：代码硬编码 vs XAML 样式/模板

**【修改前 - WinForms】**（假设你想做圆角悬停变色按钮）

```csharp
// 每个按钮都要写一遍，或者继承自绘控件（工作量巨大）
button1.FlatStyle = FlatStyle.Flat;
button1.BackColor = Color.FromArgb(14, 78, 59);
button1.FlatAppearance.MouseOverBackColor = Color.FromArgb(31, 157, 110);
```

**【修改后 - WPF】**（App.xaml 定义一次，全应用复用）

```xml
<Style x:Key="PrimaryButton" TargetType="Button">
    <Setter Property="Foreground" Value="White" />
    <Setter Property="Background" Value="{StaticResource PrimaryBrush}" />
    <Setter Property="Cursor" Value="Hand" />
    <Setter Property="Template">
        <Setter.Value>
            <!-- 重画按钮外壳：圆角 + 内容 -->
            <ControlTemplate TargetType="Button">
                <Border x:Name="bd" Background="{TemplateBinding Background}"
                        CornerRadius="6" Padding="{TemplateBinding Padding}">
                    <ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center" />
                </Border>
                <ControlTemplate.Triggers>
                    <!-- 悬停变浅色，按下变深色 —— 全自动！ -->
                    <Trigger Property="IsMouseOver" Value="True">
                        <Setter TargetName="bd" Property="Background" Value="#166D4E" />
                    </Trigger>
                    <Trigger Property="IsEnabled" Value="False">
                        <Setter TargetName="bd" Property="Opacity" Value="0.5" />
                    </Trigger>
                </ControlTemplate.Triggers>
            </ControlTemplate>
        </Setter.Value>
    </Setter>
</Style>
```

**【深度讲解】**
- **Style（样式）**：一组属性赋值（`Setter`）的集合。`{StaticResource PrimaryButton}` 就是"套用这套属性"。
- **ControlTemplate（控件模板）**：定义控件**长什么样**。WinForms 按钮的外观是系统定死的，WPF 可以把按钮重画成任何样子——这里用 `Border`（圆角背景）+ `ContentPresenter`（放内容）。
- **Trigger（触发器）**：当某个属性满足条件时自动改样式。`IsMouseOver=True` 时背景变浅——这就是 WinForms 里要写 `MouseEnter`/`MouseLeave` 事件才能实现的效果，WPF 一行 Trigger 搞定，**逻辑零代码**。
- **`TemplateBinding`**：把模板内部元素和控件属性"打通"——`Border` 的 `Background` 跟随按钮的 `Background` 属性。这样外部设置 `Background` 依然有效。

> 这一节是 WPF 和 WinForms 差距最大的地方。WinForms 开发者看 WPF 界面好看，秘密全在 Style + ControlTemplate + Trigger 这三件套里。

### 3.6 主界面 MVVM 化：300 行 code-behind → 13 行（本项目收官之战）

> 这是本项目最有教学价值的一次重构：同一个主界面，先迁移成 WPF（code-behind 写法，约 300 行），
> 再升级成 MVVM（13 行）。对比两版，你能彻底理解"MVVM 到底解决了什么"。

**【修改前：WPF 改造第一版（code-behind 写法，MainWindow.xaml.cs 约 300 行）】**

```csharp
// 这是 WPF 迁移初期的写法——其实是"用 WinForms 思维写 WPF"：
// 所有东西都堆在 code-behind 里，只是把控件从 WinForms 换成 WPF 的。
public partial class MainWindow : Window
{
    private readonly AssetRepository _assetRepository = new AssetRepository();
    private readonly DictRepository _dictRepository = new DictRepository();
    private int _loadVersion;   // 防过期数据

    private async Task LoadFilterOptionsAsync()
    {
        cmbSite.ItemsSource = await LoadOptionsAsync(DictRepository.TypeSite, "全部厂区");
        // ... 4 个下拉框逐个赋值
    }

    private async Task LoadDashboardAsync()
    {
        DataTable dt = await _assetRepository.GetKpiStatisticsAsync();
        txtTotal.Text = row["Total"]?.ToString() ?? "0";  // 手动塞进 6 个标签
        // ...
    }

    private async Task LoadAssetsAsync()
    {
        int version = ++_loadVersion;
        dgvAssets.ItemsSource = list;      // 手动赋值 DataSource
        lblStatus.Text = $"共 {list.Count} 条记录";
    }

    private async void Filter_Changed(object sender, RoutedEventArgs e)
    {
        await LoadAssetsAsync();           // 4 个下拉框共用，事件驱动
    }

    private async void MiRetire_Click(object sender, RoutedEventArgs e)  // 右键菜单事件
    {
        // ...报废逻辑
    }

    private async void MiDelete_Click(object sender, RoutedEventArgs e)  // 右键菜单事件
    {
        // ...删除逻辑
    }

    // 右键 7 项 + 侧边导航 12 项 + 筛选/搜索/刷新/新增……共 300 行
}
```

**为什么这样写？** 因为从 WinForms 迁移过来时，最省事的方式就是"事件换事件、控件换控件"，
行为 100% 复刻。作为过渡这是合理的——但要看到它的代价：**界面和逻辑全耦合在一个类里**，
没法单独测试逻辑，换界面就要动逻辑，加一个功能要碰十几个方法。

**【修改后：MVVM 写法（MainWindow.xaml.cs 只剩 13 行）】**

```csharp
public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel = new();

    public MainWindow()
    {
        InitializeComponent();
        DataContext = _viewModel;

        // Ctrl+K 聚焦搜索框（聚焦是纯 UI 操作，View 订阅 VM 事件执行）
        _viewModel.RequestFocusSearch += () => { txtSearch.Focus(); txtSearch.SelectAll(); };

        Loaded += async (_, _) => await _viewModel.InitializeAsync();
    }

    /// <summary>双击行 = 编辑设备（双击无原生命令，这是 MVVM 唯一保留的事件）</summary>
    private void DgvAssets_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_viewModel.SelectedAsset != null && CurrentUser.IsAdmin)
            _viewModel.EditAssetCommand.Execute(_viewModel.SelectedAsset);
    }
}
```

**13 行 vs 300 行，逻辑去哪了？** 全部搬进了 `ViewModels/MainViewModel.cs`。逐段看它的关键机制：

```csharp
// ① 一个字段 + [ObservableProperty] = 自动生成带通知的属性
[ObservableProperty]
private string total = "-";
// 自动生成：public string Total { get => total; set { total = value; OnPropertyChanged(); } }
// XAML 里 Text="{Binding Total}" 就能自动刷新，再也不用手动 txtTotal.Text = ...

// ② 筛选联动：属性一变，自动重载（这就是双向绑定的另一半）
partial void OnSelectedSiteChanged(string value) => OnFilterChanged();
// XAML: <ComboBox SelectedItem="{Binding SelectedSite}" />
// 用户选完 → SelectedSite 属性被赋值 → OnSelectedSiteChanged 触发 → 自动查库刷新

// ③ 命令代替事件：保存按钮不再挂 Click，而是绑命令
[RelayCommand]
private async Task EditAssetAsync(Asset? asset) { ... }
// XAML: <MenuItem Command="{Binding EditAssetCommand}" ... />
// 命令可带参数（Asset），可以被禁用（CanExecute），逻辑与按钮完全解耦

// ④ 版本号防过期没丢，只是搬进了 VM（同样的技巧，换了地方）
private async Task LoadAssetsAsync()
{
    int version = ++_loadVersion;
    List<Asset> list = await ...;
    if (version != _loadVersion) return;  // 旧查询结果直接丢弃
}
```

**右键菜单的绑定难点（讲透）**：`ContextMenu` 不是可视树的一部分，它的 `DataContext` 不会自动继承。
所以标准写法是两层穿透：

```xml
<ContextMenu DataContext="{Binding PlacementTarget.DataContext, RelativeSource={RelativeSource Self}}">
    <MenuItem Header="✏️ 编辑此设备"
              Command="{Binding EditAssetCommand}"
              CommandParameter="{Binding PlacementTarget.SelectedItem, RelativeSource={RelativeSource AncestorType=ContextMenu}}" />
</ContextMenu>
```

- 第一行：ContextMenu 自己通过 `PlacementTarget`（它依附的 DataGrid）拿到 DataContext（= MainViewModel）
- 第二行：菜单项的命令从 ContextMenu 的 DataContext 解析
- 第三行：命令参数取 `PlacementTarget.SelectedItem`（当前右键选中的资产行）

**快捷键也是声明式的（InputBindings）**：

```xml
<Window.InputBindings>
    <KeyBinding Key="F5" Command="{Binding RefreshCommand}" />        <!-- F5 刷新 -->
    <KeyBinding Key="K" Modifiers="Ctrl" Command="{Binding FocusSearchCommand}" />  <!-- Ctrl+K 聚焦搜索 -->
</Window.InputBindings>
```

**MVVM 给这个界面带来了什么？**

| 维度 | code-behind 版（300 行） | MVVM 版（13 行 + VM） |
|---|---|---|
| 界面逻辑分离 | 全耦合在 Window | 逻辑在 VM，View 只声明 |
| 筛选联动 | 4 个事件手动接 | 属性绑定自动联动 |
| 新增功能 | 加方法+加事件 | 加命令+加绑定 |
| 逻辑可测试 | 几乎不能 | VM 可以脱离 UI 单独测 |
| 右键菜单 | 7 个 Click 事件 | 7 条 Command 绑定 |

**注意一个诚实的妥协**：双击行编辑没有原生命令，WPF 的 DataGrid 也没有 DoubleClick 事件绑定，
所以保留了一个 5 行的事件转发（`DgvAssets_MouseDoubleClick` → 调 VM 命令）。
MVVM 不是"零事件"，而是"事件只做 UI 专属的事，逻辑全部进命令"。

---

## 第 4 章 本项目用到的 WPF 核心技术拆解

### 4.1 XAML 布局逻辑

**Grid 的行列定义（本项目最常用）**

```xml
<Grid>
    <Grid.RowDefinitions>
        <RowDefinition Height="Auto" />  <!-- 行高=内容高度 -->
        <RowDefinition Height="*" />     <!-- 行高=剩余空间 -->
    </Grid.RowDefinitions>
</Grid>
```

| 值 | 含义 | 什么时候用 |
|---|---|---|
| `Auto` | 按内容自动撑高/撑宽 | 标题、筛选行、状态栏 |
| `*` | 占据剩余空间（按比例分） | 表格区（希望尽量大） |
| 固定数字（如 `200`） | 固定尺寸 | 侧边栏 |

**Margin 与 Alignment（WPF 布局的精髓）**

- `Margin="0,0,0,12"`：**外间距**，顺序是 左,上,右,下。作用是把控件"推开"，类似 WinForms 的 `Padding` 但语义是外边距。
- `HorizontalAlignment="Left"` / `VerticalAlignment="Center"`：**对齐方式**。WinForms 里控件靠 `Location` 摆放；WPF 里靠"容器 + 对齐 + Margin"这套**流式布局**。

> 💡 思维转换：WinForms 问"控件放在哪个坐标？"，WPF 问"控件放在哪个容器、怎么对齐、留多少边距？"——窗口大小变了，WPF 的布局自动适应，WinForms 的坐标会错位。

### 4.2 数据绑定（Binding）

**一句话**：`{Binding 属性名}` = "从这里拿数据，数据变了自动刷新我"。

本项目三个典型用法：

```xml
<!-- ① DataGrid 列绑定对象属性 -->
<DataGridTextColumn Header="资产编号" Binding="{Binding SwNo}" />

<!-- ② StringFormat：日期格式化 -->
<DataGridTextColumn Header="最后修改" Binding="{Binding UpdatedAt, StringFormat=yyyy-MM-dd HH:mm}" />

<!-- ③ 绑定是双向的还是单向的，由控件的属性默认值决定 -->
```

**Binding 的模式（Mode）**：

| Mode | 方向 | 本项目场景 |
|---|---|---|
| `OneWay` | 数据 → 界面（只读） | DataGrid 显示列表（默认） |
| `TwoWay` | 数据 ⇄ 界面 | 表单输入框 ← 目前项目用代码赋值，没用双向绑定 |
| `OneTime` | 只读一次 | 静态信息 |

**UpdateSourceTrigger**：决定"什么时候把界面的值写回数据源"。`PropertyChanged`（每敲一个字就写回）、`LostFocus`（失焦才写回）、`Default`（TextBox 默认是 LostFocus）。

> 目前项目表单还是代码赋值（`txtSWNo.Text = asset.SwNo`），这是路线 1 的正常现象。等你学 MVVM 时，会改成 `<TextBox Text="{Binding Asset.SwNo, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged}" />`——代码里就彻底没有"赋值控件"这种事了。

**DataContext（数据上下文）——绑定能生效的根基**

绑定的完整链路是：**控件 → 沿可视化树向上找 DataContext → 按 Path 取属性**。

```csharp
// 假设你在 MVVM 里这样设（本项目暂未用，但要理解原理）
this.DataContext = new MainViewModel();  // 整个窗口的数据来源
```

```xml
<TextBlock Text="{Binding Total}" />   <!-- 找 DataContext.Total -->
```

控件自己没有 DataContext 就往父级找，找到为止。DataGrid 每行还会自动把自己的 DataContext 设为该行对象——所以列里写 `{Binding SwNo}` 才能取到每行自己的 `SwNo`。

### 4.3 通知机制：INotifyPropertyChanged 与 ObservableCollection

**为什么需要通知？**

绑定只负责"读取"。如果数据变了，界面怎么知道要刷新？答案是**通知**。

- **普通对象属性**：实现 `INotifyPropertyChanged`，属性 setter 里调用 `OnPropertyChanged(nameof(属性名))`，界面立刻刷新。**不实现，改了界面不变**（新手第一坑！）。
- **集合**：`ObservableCollection<T>` 自带通知，增删元素时界面自动加行/删行。**用 `List<T>` 就不行**——必须整个重新赋值 `ItemsSource`。

本项目目前用 `List<Asset>` + 重新赋值 `ItemsSource` 的方式（简单粗暴，数据量不大没问题）。等你上 MVVM，会换成：

```csharp
public class AssetViewModel : INotifyPropertyChanged
{
    private string _status;
    public string Status
    {
        get => _status;
        set { _status = value; OnPropertyChanged(nameof(Status)); }  // 通知界面
    }
    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged(string name)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public ObservableCollection<AssetViewModel> Assets { get; } = new();
```

**这套机制怎么运作的？** 界面给对象"订阅"了 PropertyChanged 事件；setter 一赋值就触发事件；WPF 收到事件后重新执行对应的 Binding，把新值画出来。**这是 WPF 数据驱动 UI 的核心引擎。**

### 4.4 值转换器（IValueConverter）

**为什么需要？** 数据库里存的是字符串 `"在用"`，界面上可能想显示成绿色 + 粗体；数据库里存 `"1"`，界面上想显示"是"。类型/表现不匹配时，用转换器。

**本项目用的转换场景**（当前用了代码直接判断）：

```csharp
// 目前：代码里判断，设置 Visibility
grpNetwork.Visibility = AssetDeviceTypes.NetworkTypes.Contains(cmbDeviceType.Text)
    ? Visibility.Visible
    : Visibility.Collapsed;
```

**MVVM 里的标准做法**（转换器，供你学习）：

```csharp
public class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => (bool)value ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
```

```xml
<!-- 在资源里注册一次 -->
<BoolToVisibilityConverter x:Key="BoolToVis" />

<!-- 随处使用：设备类型是网络设备时显示网络信息组 -->
<Border Visibility="{Binding IsNetworkDevice, Converter={StaticResource BoolToVis}}">
    ...网络设备专属字段...
</Border>
```

**转换器怎么运作的？** Binding 读取数据后，先经过 `Convert()` 把原始值变成界面要的值，再交给控件。反向（界面写回数据）走 `ConvertBack()`。

**本项目的状态颜色**（以后可以升级的点）：现在 KPI 数字的颜色是 XAML 写死的（`Foreground="#1F9D6E"`）。如果以后想做"状态→颜色"的动态映射，就写一个 `StatusToBrushConverter`。

---

## 第 5 章 避坑指南与学习路径

### 5.1 WinForms 开发者最容易犯的 5 个错误

**① 到处写 `myButton.IsEnabled = false`（或赋值控件属性）**

- 错误示范：逻辑代码里四处给控件赋值。
- 问题：逻辑和界面耦合死了，逻辑没法单独测试，界面一改逻辑全崩。
- 正确方向（MVVM）：属性 + 绑定，逻辑只改属性，界面自动刷新。
- 本项目现在这样写是**过渡期允许的**，但你要知道这是"技术债"，将来要还。

**② 以为绑定会自动同步，结果界面不动**

- 错误示范：`public string Name { get; set; }` 普通属性，改了值界面不变。
- 原因：忘了实现 `INotifyPropertyChanged`。
- 记住口诀：**绑定对象要么实现 INotifyPropertyChanged，要么就别指望它自动刷新。**

**③ 用 `List<T>` 绑集合，增删后界面不更新**

- 正确做法：`ObservableCollection<T>`。List 不会通知"我多了个元素"。

**④ 把 WinForms 布局思维带进来：到处用固定坐标**

- 错误示范：想找"X/Y 坐标"属性——WPF 的 `Canvas.Left` 才勉强算，而且**不该常用**。
- 正确做法：Grid/StackPanel/DockPanel + Margin + Alignment。**窗口缩放时界面要能自适应**，这是 WPF 布局的终极目标。

**⑤ 在异步事件里忘记 UI 线程规则 / 或反过来不敢改控件**

- 好消息：WPF 里 `await` 之后**自动回到 UI 线程**，直接改控件没问题，不需要 `Invoke`。
- 但注意：`await Task.Run(...)` 里的代码不在 UI 线程——**不要在里面碰控件**，把数据算好返回，UI 操作放 `await` 之后。

**附加小坑**（本项目中真实踩到过）：
- `Enabled` → `IsEnabled`；`Text` → `Text`（相同）但 `Label` → `TextBlock`；
- `ShowDialog()` 返回 `bool?`，判断用 `== true`；
- `DateTimePicker.Value` → `DatePicker.SelectedDate`（可空 `DateTime?`，要 `?? DateTime.Today` 兜底）。

### 5.2 接下来优先突破的 3 个点

**① MVVM 模式（第一优先级）**

这是 WPF 的灵魂。学习顺序：
1. 先搞懂 `INotifyPropertyChanged` 和 `ObservableCollection<T>`（第 4.3 节）。
2. 再学 `ICommand`：把按钮 Click 变成命令对象（`RelayCommand`），XAML 里 `Command="{Binding SaveCommand}"`。
3. 最后学 `DataContext` 的传递（窗口 → 用户控件 → 列表项）。
4. 建议安装社区 MVVM 工具包（`CommunityToolkit.Mvvm`），用 `[ObservableProperty]` 生成属性，少写 90% 样板代码。

把本项目的一个窗口（比如 AssetEditWindow）改造成 MVVM，就是你最好的练习。

**② DataTemplate 与控件模板（界面能力的核心）**

- `DataTemplate`：决定"一类数据在界面里长什么样"。比如让每台资产在列表里显示成卡片而不是表格行。
- `ControlTemplate` + `Trigger` + `Style`（第 3.5 节）：自己造控件外观。
- 学会这组能力，你就能做出 WinForms 做不出来的界面，也才能真正理解"WPF 界面 = 数据 + 模板"。

**③ 动画与行为（让界面"活"起来）**

- `Storyboard` / `DoubleAnimation`：过渡动画（卡片淡入、弹窗缩放）。
- 先把布局和绑定学扎实再来，动画是锦上添花。

### 5.3 给初级开发者的建议路线图

```
第 1 步：把本指南第 2 章的表过一遍（控件映射）
第 2 步：动手改本项目的 XAML —— 换颜色、换布局、加一个按钮
第 3 步：把第 4 章的技术逐个在代码里"找出来"——这个绑定在哪、那个样式在哪
第 4 步：学 MVVM（5.2 ①），用 CommunityToolkit.Mvvm 改造 AssetEditWindow
第 5 步：学 DataTemplate + ControlTemplate，把 KPI 卡片做成自定义模板
第 6 步：回来看第 1 章 1.4 节——你会发现当初的"两条路线"你已经全懂了
```

---

## 第 6 章 部署与切换（WPF 版替换 WinForms 版）

> 前 5 章教你"怎么写 WPF"，这一章教你怎么**把正式环境切到 WPF 版**。
> 适合在迁移全部完成后、准备上线时阅读。

### 6.1 两个程序的关系（先看这个！）

```
ITAssetManager/          ← WinForms 项目（旧入口，保留源码）
├── ITAssetManager.exe   ← 旧入口，上线后不再使用
├── Views/*.cs           ← WinForms 窗体（已迁移完，闲置）
└── Models/Repositories/Services/Utils/Core/AssetConstants.cs
                          ← 数据访问层源码（被 WPF 项目【链接引用】）

ITAssetManager.Wpf/      ← WPF 项目（新入口）
└── 通过 <Compile Include="..\ITAssetManager\..."> 链接共享数据层
```

**⚠️ 最关键的一条：`ITAssetManager/` 目录永远不能删！**
WPF 项目通过**链接文件**复用旧项目下的数据层源码（一份源码、两个程序集）。
删掉旧目录 = 共享层丢失 = WPF 项目编译失败。所谓"归档"是**停用旧入口**，不是删源码。

### 6.2 发布构建

```bash
# 框架依赖版（目标机器需装 .NET 10 Desktop Runtime，包最小）
dotnet publish ITAssetManager.Wpf/ITAssetManager.Wpf.csproj -c Release -r win-x64 --self-contained false -o publish

# 自包含版（无需装运行时，包较大）
dotnet publish ITAssetManager.Wpf/ITAssetManager.Wpf.csproj -c Release -r win-x64 --self-contained true -o publish
```

发布后关键文件：`ITAssetManager.Wpf.exe`（入口）、`ITAssetManager.Wpf.dll.config`（加密连接串）、
其余 dll（含共享层编译产物）。`DbConnStr.local.txt` **不会随发布生成**，需按 6.4 手动放置。

**发布后自检（务必用不存在的库名验证完整建库路径）**：

```bash
cd publish && ./ITAssetManager.Wpf.exe --init-db ITAssetDb_Test && echo $?
# 期望 0，且数据库出现 9 张表 + 1 管理员 + 19 条字典种子
```

> 🔧 迁移教训：WPF 项目曾漏掉 `ITAssetDb_init.sql` 的 `<EmbeddedResource>`，导致发布版
> "库不存在需全量建库"时失败（平时库已存在走快速路径不暴露）。已修复并实测。

### 6.3 数据库初始化（新机器零配置）

| 场景 | 行为 |
|---|---|
| 正常启动 | 登录前自动初始化：库存在则跳过，不存在则建库建表+种子数据 |
| `--init-db [库名]` | 命令行模式，只初始化后退出（exit 0/1），供部署脚本调用 |
| SQL Server 未启动 | 5 秒超时，弹窗提示，程序继续启动 |

### 6.4 连接串配置（多设备部署核心）

优先级：`DbConnStr.local.txt`（程序目录明文，优先）→ `App.config`（AES 加密，回退）。
每台设备在程序目录放一行明文连接串即可，**不用改 App.config、不用加密**：

```
Server=127.0.0.1,14330;Database=ITAssetDb;User Id=sa;Password=你的密码;TrustServerCertificate=True;
```

常见写法：默认实例 `Server=127.0.0.1;...`；命名实例 `Server=127.0.0.1\MSSQLSERVER1;...`；
指定端口 `Server=127.0.0.1,14330;...`。

> ⚠️ 本机 1433 被 Hyper-V 端口排除占用，SQL Server 用静态端口 14330（见 `docs/port-1433-troubleshooting.md`）。

### 6.5 切换启动入口与归档

**切换**：把桌面/开始菜单快捷方式指向 `ITAssetManager.Wpf.exe` 即可（两版共用同一个库，回滚只需改回快捷方式）。

**归档 5 步**：① 停止发布旧 exe；② 从解决方案移除 `ITAssetManager.csproj`（保留文件）；
③ **保留 `ITAssetManager/` 目录**（共享层被链接引用）；④ 文档标注"WPF 版为正式版"；
⑤ 稳定运行后把闲置的 WinForms 窗体/UITheme/SidebarNav/Program 移入 `ITAssetManager/_archive/`。

**回滚**：快捷方式改回旧 exe 即可，数据库零操作（两版共用同一库、共享层无分叉）。

### 6.6 常见问题

| 问题 | 原因 | 解决 |
|---|---|---|
| 发布版提示"未找到内嵌初始化脚本" | WPF csproj 缺 EmbeddedResource | 补上 `ITAssetDb_init.sql` 嵌入并重新发布 |
| error 40 无法连接 | 连接串实例名/端口错 | 检查 `DbConnStr.local.txt` |
| 建库"套接字访问被拒绝" | 1433 被 Hyper-V 排除 | 换排除范围外端口，见排查文档 |
| 新机器无 .NET 运行时 | 用了框架依赖版 | 装 .NET 10 Desktop Runtime 或改自包含发布 |

---

## 附录：本项目 WPF 文件速查

| 文件 | 内容 | 值得学习的点 |
|---|---|---|
| `App.xaml` | 全局颜色/样式/控件模板 | Style、ControlTemplate、Trigger、StaticResource |
| `MainWindow.xaml` | 主界面（MVVM）：侧边栏+KPI+筛选+表格+右键菜单 | Grid 布局、UniformGrid、DataGrid 列绑定、ContextMenu 命令绑定、InputBindings |
| `ViewModels/MainViewModel.cs` | 主界面 ViewModel：KPI/筛选/搜索/表格/右键命令/导航 | ObservableProperty、RelayCommand、Partial 方法联动筛选、版本号防过期 |
| `MainWindow.xaml.cs` | 主界面薄视图（只剩双击转发） | MVVM 瘦身后的最小 code-behind |
| `AssetEditWindow.xaml.cs` | 新增/编辑表单 | 防重复提交、DialogResult、下拉值合并 |
| `TransferWindow.xaml.cs` | 设备转移 | 表单收集 + 仓储事务 |
| `DashboardWindow.xaml.cs` | 图表分析（ScottPlot） | 数据 → 图表的转换、图表库接入 |
| `LoginWindow.xaml.cs` | 登录 | 回车提交、防连点 |
| `App.xaml.cs` | 启动入口 | 数据库自动初始化、--init-db 命令行模式 |

> 学 WPF 最好的老师就是你手边的这份代码。每读一个文件，对照本指南找"它用了哪个技术、为什么这么用"，比看十本教程都有效。

## 附录 B：相关文档导航

| 文档 | 内容 |
|---|---|
| 第 6 章（本指南） | **部署与切换**：发布命令、数据库初始化、连接串覆盖文件、归档旧项目、回滚 |
| `docs/wpf-migration.md` | 迁移计划与 19 个模块的进度明细 |
| `docs/deployment.md` | 部署说明（备份脚本、定时任务） |
| `docs/port-1433-troubleshooting.md` | SQL Server 端口被 Hyper-V 排除的排查记录 |
