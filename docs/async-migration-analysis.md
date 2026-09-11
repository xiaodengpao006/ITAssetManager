# 伪异步 → 真异步 ADO.NET 改造分析

> 目标:把全项目 `await Task.Run(() => SqlHelper.ExecuteXxx(...))` 的"伪异步"替换为真正的异步 ADO.NET(`async/await` + `SqlCommand.ExecuteXxxAsync`)。
> 结论先行:**完全可行,风险低,纯机械性改造;仓储层方法签名不变,视图层几乎无需感知;预计 14 个文件、约 500 行改动。**
>
> **实施状态(2026-08-12):全部落地。** SqlHelper 新增 4 个 Async 方法;5 个仓储剥除 Task.Run 并补 Async 薄封装;全部视图(含 FormImport/FormLogHistory/FormQrCode)改为直接 await;源码 0 处 `Task.Run`。同步方法清理完成:仓储 9 个同步方法已删,`EnsureSchema` 亦改为异步;SqlHelper 四个公共方法全部为 Async,**同步方法清零**。剩余可选优化:取消令牌、FormImport 事务化。

---

## 1. 现状与问题

### 现状模式

`SqlHelper` 四个公共方法全部是同步的:

```csharp
public static DataTable ExecuteTable(string sql, params SqlParameter[] parameters)      // SqlDataAdapter.Fill
public static int      ExecuteNonQuery(string sql, params SqlParameter[] parameters)    // ExecuteNonQuery
public static int      ExecuteInTransaction(params (string Sql, SqlParameter[] Parameters)[] commands)
public static void     WriteLog(string swNo, string actionType, string details, string operatorName)
```

仓储层与视图层用 `Task.Run` 包装同步调用,假装异步:

```csharp
public async Task<List<User>> GetUsersAsync()
{
    DataTable dt = await Task.Run(() => SqlHelper.ExecuteTable(sql));
    // ...
}
```

### 问题

1. **线程池空转**:`Task.Run` 把同步阻塞 I/O 丢到线程池线程,线程在等待 SQL Server 响应期间被白白占用;WinForms 端 UI 线程确实不卡了,但代价是线程池抖动。
2. **无取消机制**:没有 `CancellationToken`,快速切换筛选时的 `_loadVersion` 只能"丢弃过期结果",不能真正中止在途查询。
3. **每调用新建连接**:`SqlHelper` 每次调用 `new SqlConnection`,连接池虽兜底,但与 `OpenAsync` 直连相比多一层开销;批量导入逐行插入时尤其明显。
4. **双重调度**:视图层 `await Task.Run(() => repo.GetXxx())` 外层又套一层 `Task.Run`(如 Form1/FormDashboard/FormRecycleBin/FormLogin 共约 15 处),同一次查询被卸载两次。
5. **误导性 API**:方法名带 `Async` 却无异步 I/O,后续维护者容易在此基础上叠加错误假设。

---

## 2. 可行性

- **驱动层支持完备**:`SqlConnection.OpenAsync`、`SqlCommand.ExecuteReaderAsync` / `ExecuteNonQueryAsync`、`SqlTransaction` 的异步版本(`BeginTransactionAsync` 于 .NET 5+/SqlClient 4+ 可用)全部现成。
- **接口签名不变**:所有仓储方法**已经是** `async Task<T>`,改造只替换内部实现,调用方(视图)签名层面零感知。
- **UI 线程模型兼容**:WinForms 事件处理器本就是 `async void` + 捕获 `WindowsFormsSynchronizationContext`;真异步的 `await` 恢复点与现在的 `await Task.Run` 完全一致(都回到 UI 线程),甚至更少线程切换。
- **唯一的技术注意点**:`SqlDataAdapter.Fill` 没有异步版本,`ExecuteTableAsync` 需改用 `ExecuteReaderAsync`(异步取流)+ `dt.Load(reader)`(同步装载),属成熟模式。

---

## 3. 目标模式

```csharp
// SqlHelper 新增(方法名 Async,同步版本保留过渡)
public static async Task<DataTable> ExecuteTableAsync(string sql, params SqlParameter[] parameters)
{
    using var conn = new SqlConnection(connStr);
    using var cmd  = new SqlCommand(sql, conn);
    if (parameters is { Length: > 0 }) cmd.Parameters.AddRange(parameters);

    await conn.OpenAsync();
    using var reader = await cmd.ExecuteReaderAsync();
    // DataTable 没有 LoadAsync：异步取流 + 同步装载（网络 I/O 已异步化，装载为内存操作）
    var dt = new DataTable();
    dt.Load(reader);
    return dt;
}

public static async Task<int> ExecuteNonQueryAsync(string sql, params SqlParameter[] parameters)
{
    using var conn = new SqlConnection(connStr);
    using var cmd  = new SqlCommand(sql, conn);
    if (parameters is { Length: > 0 }) cmd.Parameters.AddRange(parameters);
    await conn.OpenAsync();
    return await cmd.ExecuteNonQueryAsync();
}

public static async Task<int> ExecuteInTransactionAsync(params (string Sql, SqlParameter[] Parameters)[] commands)
{
    using var conn = new SqlConnection(connStr);
    await conn.OpenAsync();
    await using var tx = (SqlTransaction)await conn.BeginTransactionAsync();
    try
    {
        int result = 0;
        foreach (var (Sql, Parameters) in commands)
        {
            await using var cmd = new SqlCommand(Sql, conn, tx);
            if (Parameters is { Length: > 0 }) cmd.Parameters.AddRange(Parameters);
            result = await cmd.ExecuteNonQueryAsync();
        }
        await tx.CommitAsync();
        return result;
    }
    catch { await tx.RollbackAsync(); throw; }
}

public static async Task WriteLogAsync(string swNo, string actionType, string details, string operatorName = "Admin")
{
    try { await ExecuteNonQueryAsync("INSERT INTO Asset_Logs ...", /* 参数 */); }
    catch { /* 日志失败不阻断主流程(维持现状语义) */ }
}
```

仓储层的机械替换:

```csharp
// 之前
DataTable dt = await Task.Run(() => SqlHelper.ExecuteTable(sql));
// 之后
DataTable dt = await SqlHelper.ExecuteTableAsync(sql);
```

多语句方法(如 `CreateTaskAsync` 的 `INSERT; SELECT SCOPE_IDENTITY()`、`DeleteTaskBatchAsync` 的双 DELETE)拆成顺序 `await` 即可,语义不变。

---

## 4. 影响面清单(精确)

全项目 `Task.Run` 共 **52 处**;另视图层有 **5 处直接同步调用 SqlHelper**。

### 4.1 SqlHelper(1 文件)

| 变更 | 量 |
|---|---|
| 新增 4 个 Async 方法(`ExecuteTableAsync` / `ExecuteNonQueryAsync` / `ExecuteInTransactionAsync` / `WriteLogAsync`) | ≈ 110 行 |
| 同步版本**保留**(FormLogHistory/FormQrCode/FormImport 仍在用) | 0 |

### 4.2 Repositories(5 文件,≈ 50 处 Task.Run)

| 文件 | 方法数 | 说明 |
|---|---|---|
| `UserRepository.cs` | 8 | 全量机械替换 |
| `InventoryRepository.cs` | 12 | 含 2 个多语句方法,拆顺序 await |
| `AssetRepository.cs` | 10 | `GetFilteredAssetListAsync` 内层 `Task.Run(GetFilteredAssets)` 改为 await 同步方法或为其加 Async 版本 |
| `WorkOrderRepository.cs` | 2 | 机械替换 |
| `KnowledgeBaseRepository.cs` | 2 | 机械替换 |

签名全部不变 → **Form2/Form3/FormChangePassword/FormInventory/FormKnowledgeBase/FormUserManagement/FormWorkOrder/FormTransfer 无需改动**(它们只 await 仓储方法)。

### 4.3 Views(8 文件,≈ 17 处)

| 文件 | 处数 | 处理方式 |
|---|---|---|
| `Form1.cs` | 11 | 其中 8 处是 `await Task.Run(() => _assetRepository.同步方法())` → 为该批同步方法(GetAssetsByName / GetFilteredAssets / GetKpiStatistics / GetDistinctOptions / SoftDeleteAsset)补 Async 版本后去掉 Task.Run;2 处裸 SqlHelper(报废/软删除日志)改 `await` Async;`EnsureSchema` 可保持同步 |
| `FormDashboard.cs` | 2 | 同上(GetKpiStatistics / GetDashboardData 补 Async) |
| `FormRecycleBin.cs` | 3 | 同上(GetRecycleBinAssets / RestoreAsset / PurgeAsset 补 Async) |
| `FormTransfer.cs` | 1 | 改 `await _assetRepository.GetAssetBySwNoAsync` 或补 Async 查询 |
| `FormLogin.cs` | 1 | 改为 `await SqlHelper.ExecuteTableAsync` |
| `FormImport.cs` | 3(同步) | 导入按钮改 `async void`;逐行 INSERT 建议改用 `ExecuteNonQueryAsync` 并报告进度;也可先用 `ExecuteInTransactionAsync` 整批入库(顺便解决"逐行建连接"问题) |
| `FormLogHistory.cs` | 1(同步) | `LoadLogs()` 改 `async Task` + `await ExecuteTableAsync`;`FormLogHistory_Load` 改 `async void` |
| `FormQrCode.cs` | 1(同步) | `GenerateAssetLabel()` 改 `async void` + `await ExecuteTableAsync` |

> 说明:第 4.3 节"补 Async 版本"的同步仓储方法(GetAssetsByName、GetKpiStatistics、GetDistinctOptions、GetFilteredAssets、GetDashboardData、SoftDeleteAsset、GetRecycleBinAssets、RestoreAsset、PurgeAsset)数量约 9 个,每个是 ≈10 行的薄包装(`return await SqlHelper.ExecuteTableAsync(...)`),属于仓储层的增量而非视图层改动。

## 5. 改动量估算

| 项 | 文件数 | 估算行数(增删合计) |
|---|---|---|
| SqlHelper 新增 Async 方法 | 1 | ~110 |
| 仓储层剥 Task.Run + 补 9 个 Async 薄方法 | 5 | ~260 |
| 视图层去 Task.Run / 同步改异步 | 8 | ~130 |
| **合计** | **14** | **~500** |

工作量评估:纯机械替换为主,1 名熟悉代码者半天到一天(含编译 + 手工回归:登录、主列表加载、筛选、导出、盘点扫码、导入、回收站)。

## 6. 风险与注意事项

1. **UI 线程安全**:`async void` 事件处理器在真异步下 `await` 后回到 UI 线程,与现状一致;但注意改造过程中不要把 `await` 变成 `.Result/.Wait()`(会死锁),也不要把 `async` 方法里的异常吞掉——`ExecuteTableAsync` 抛出的异常由现有 try/catch 处理,行为不变。
2. **版本号防护必须保留**:`_loadVersion`/`_chartVersion` 丢弃过期结果的逻辑是并发正确性的关键,真异步(更快返回)不会削弱它,但不要顺手删掉。
3. **`DataTable` 装载细节**:`DataTable` 没有 `LoadAsync`,`ExecuteTableAsync` 用 `ExecuteReaderAsync` 异步取流后 `dt.Load(reader)` 同步装载(装载是内存操作,耗时可忽略);reader 用 `using` 释放,`Load` 已消费完结果集,勿再 `reader.NextResult()`。
4. **`BeginTransactionAsync` 返回 `DbTransaction`**:需转型 `SqlTransaction` 才能传入 `SqlCommand`,注意 `await using` 配合 `DisposeAsync`。
5. **FormImport 是特殊点**:同步循环内逐行 INSERT + 每次建连接,是本次改造中唯一需要"重新设计"而非"机械替换"的位置;建议顺带用事务 + 进度条,但**别在本次改造里顺手重写业务逻辑**,控制风险面。
6. **WriteLog 语义保持**:日志失败静默(`catch` 吞掉)的现状是有意设计(注释明示"日志记录失败不应阻断主业务流程"),Async 版本必须保留该行为。
7. **同步版本保留策略**:改造完成后 `SqlHelper.ExecuteTable` 等同步方法仅剩 FormLogHistory/FormQrCode/FormImport(改造后)/无引用,可在确认无引用后删除;建议分两步:先加 Async 全量切换,下个迭代再删同步方法。
8. **不要顺带改其他东西**:本次改造应只动"异步化"相关代码;密码哈希、状态值中英文化、分层重构等是独立议题(见 `docs/architecture.md` §6)。

## 7. 建议实施顺序

1. SqlHelper 增加 4 个 Async 方法(可编译、不影响现有调用)。
2. 仓储层:5 个文件剥 Task.Run + 补 9 个 Async 薄方法;编译通过。
3. 视图层 8 个文件去 Task.Run / 同步改异步。
4. `git diff` 全量自查,确认**无任何 `Task.Run` 残留**、无 `async void` 意外引入。
5. 手工回归:登录 → 主列表 → 筛选/搜索 → CSV 导出 → 新增/编辑 → 转移 → 报废 → 回收站 → 盘点扫码 → 批量导入 → 知识库/工单。
6. (可选)下一迭代删除 SqlHelper 同步方法,并评估为关键查询接入 `CancellationToken`。
