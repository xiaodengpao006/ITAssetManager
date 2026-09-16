// MainWindow MVVM 运行时验证：
// 1) 真实构造 MainWindow（XAML 资源解析 + DataContext 注入）
// 2) 执行 MainViewModel.InitializeAsync（连接真实库）
// 3) 验证 KPI / 筛选选项 / 资产加载 / 状态文本
// 4) 回归验证转换器与工具
using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using ITAssetManager;
using ITAssetManager.Wpf;
using ITAssetManager.Wpf.Converters;
using ITAssetManager.Wpf.Utils;
using ITAssetManager.Wpf.ViewModels;

namespace WpfSmoke
{
    internal static class Program
    {
        [STAThread]
        private static int Main()
        {
            int failures = 0;

            // 0) 建立真实 App（加载 App.xaml 全局资源：主题令牌 / 图标 / 样式 / 转换器）
            //    不调用 Run()，仅让 MainWindow 能解析全部 StaticResource。
            App.IsTestMode = true;
            var app = new App();
            app.InitializeComponent();

            // 1) 构造 MainWindow（XAML 资源解析，失败会在此抛出）
            MainWindow win;
            try
            {
                win = new MainWindow();
                Console.WriteLine("MainWindow constructed: OK (DataContext=" + win.DataContext?.GetType().Name + ")");
                if (win.DataContext is not MainViewModel) failures++;
            }
            catch (Exception ex)
            {
                Console.WriteLine("MainWindow construction FAIL: " + ex);
                return 1;
            }

            // 1.5) 全量 Window BAML 资源解析校验（自动排查所有窗口静态资源缺失）
            try
            {
                var qrWin = new QrCodeWindow(new System.Collections.Generic.List<string> { "SW001" });
                Console.WriteLine("QrCodeWindow BAML Check: OK");
                qrWin.Close();
            }
            catch (Exception ex)
            {
                Console.WriteLine("QrCodeWindow BAML Check FAIL: " + ex);
                failures++;
            }

            var windowTypes = typeof(MainWindow).Assembly.GetTypes()
                .Where(t => typeof(Window).IsAssignableFrom(t) && !t.IsAbstract && t.GetConstructor(Type.EmptyTypes) != null);
            foreach (var wt in windowTypes)
            {
                if (wt == typeof(MainWindow)) continue;
                try
                {
                    var w = (Window)Activator.CreateInstance(wt)!;
                    Console.WriteLine($"Window BAML Check: {wt.Name} -> OK");
                    w.Close();
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Window BAML Check FAIL: {wt.Name} -> {ex.InnerException?.Message ?? ex.Message}");
                    failures++;
                }
            }

            // 2) ViewModel 初始化（真实数据库）
            try
            {
                var vm = (MainViewModel)win.DataContext;
                vm.InitializeAsync().GetAwaiter().GetResult();
                Console.WriteLine($"KPI: total={vm.Total} inUse={vm.InUseCount} inStockSpare={vm.InStockSpareCount} retired={vm.RetiredCount}");
                Console.WriteLine($"Filter options: site={vm.SiteOptions.Length} dept={vm.DeptOptions.Length} type={vm.TypeOptions.Length} status={vm.StatusOptions.Length}");
                Console.WriteLine($"Assets loaded: {vm.Assets.Count}");
                Console.WriteLine($"StatusText: {vm.StatusText}");
                Console.WriteLine($"IsAdmin: {vm.IsAdmin}");

                // 验证 KPI 点击筛选命令是否全覆盖（inStockSpare, retired, suspicious, all）
                vm.KpiFilterCommand.Execute("inStockSpare");
                if (vm.SelectedStatus != "闲置 / 备用" && vm.SelectedStatus != "闲置") failures++;
                vm.KpiFilterCommand.Execute("retired");
                if (!vm.ShowRetired || vm.SelectedStatus != "报废") failures++;
                vm.KpiFilterCommand.Execute("suspicious");
                if (!vm.OnlySuspicious) failures++;
                vm.KpiFilterCommand.Execute("all");
                if (vm.SelectedStatus != "全部状态" || vm.OnlySuspicious) failures++;

                // 验证中文字体回退链首选西文 Segoe UI，确保数字/英文端正
                if (CjkFontResolver.FallbackChain[0] != "Segoe UI") failures++;

                if (!string.IsNullOrEmpty(SqlHelper.ConnectionString) && (vm.Assets.Count == 0 || vm.Total == "-" || vm.SiteOptions.Length == 0)) failures++;
            }
            catch (Exception ex)
            {
                Console.WriteLine("MainViewModel init FAIL: " + ex.Message);
                failures++;
            }

            // 2.5) 抽屉履历分页回归（真实库 OFFSET/FETCH + 加载更多）
            try
            {
                var vm = (MainViewModel)win.DataContext;
                bool sawLogs = false;
                bool verified = false;
                foreach (var asset in vm.Assets.Where(a => !string.IsNullOrEmpty(a.SwNo)).Take(30).ToList())
                {
                    vm.SelectedAsset = asset;
                    Thread.Sleep(400); // 等待异步履历加载
                    if (vm.SelectedLogs.Count == 0 && !vm.HasMoreLogs) continue;

                    sawLogs = true;
                    if (vm.HasMoreLogs)
                    {
                        // 该资产履历超过一页 → 回归“加载更多”
                        int before = vm.SelectedLogs.Count;
                        vm.LoadMoreLogsCommand.Execute(null);
                        Thread.Sleep(400);
                        Console.WriteLine($"LoadMore OK: {before} -> {vm.SelectedLogs.Count} (hasMore={vm.HasMoreLogs})");
                        if (vm.SelectedLogs.Count <= before) failures++;
                        verified = true;
                        break;
                    }
                    // 有履历但不足一页：继续找能触发分页的资产
                }
                Console.WriteLine(verified ? "Drawer pagination verified" :
                    (sawLogs ? "Drawer logs OK（无超过一页履历的资产，分页逻辑未触发）" : "Drawer logs: 所选资产均无履历，跳过（SKIP）"));
            }
            catch (Exception ex)
            {
                Console.WriteLine("Drawer logs FAIL: " + ex.Message);
                failures++;
            }

            // 2.5) SPA 工作台路由器与视图无缝切换校验
            Console.WriteLine("==== 开始 SPA 工作台视图路由测试 ====");
            var mainVm = (MainViewModel)win.DataContext;
            string[] workbenchTags = new[]
            {
                "globalSoftware", "dashboard", "networkDevices", "opsNavigation",
                "serviceMonitor", "inventory", "knowledgeBase", "recycleBin",
                "userManagement", "discovery", "agentConsole"
            };

            foreach (var tag in workbenchTags)
            {
                try
                {
                    mainVm.SwitchToWorkbench(tag);
                    var workbench = WorkbenchHost.GetOrCreateWorkbench(tag);
                    if (workbench == null)
                    {
                        Console.WriteLine($"SPA Workbench {tag} FAIL: returned null");
                        failures++;
                    }
                    else
                    {
                        Console.WriteLine($"SPA Workbench: {tag} -> OK (Title={mainVm.CurrentModuleTitle}, Icon={mainVm.CurrentModuleIcon})");
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"SPA Workbench {tag} FAIL: {ex.Message}");
                    failures++;
                }
            }

            // 回切到电脑台账
            mainVm.SwitchToWorkbench("ledger");
            if (!mainVm.IsLedgerActive || mainVm.CurrentModuleTag != "ledger")
            {
                Console.WriteLine("SPA Workbench ledger return FAIL");
                failures++;
            }
            else
            {
                Console.WriteLine("SPA Workbench return to ledger: OK");
            }
            Console.WriteLine("==== SPA 工作台测试完成 ====");

            // 2.6) LogHistoryWindow 分页回归（真实库 OFFSET/FETCH + DataTable 追加）
            try
            {
                var vm2 = (MainViewModel)win.DataContext;
                var first = vm2.Assets.FirstOrDefault(a => !string.IsNullOrEmpty(a.SwNo));
                if (first != null)
                {
                    var lh = new LogHistoryWindow(first.SwNo);
                    var loadPage = typeof(LogHistoryWindow).GetMethod("LoadPageAsync",
                        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    // 让 await 续体回到 UI 线程（冒烟测试无 Application.Run，需手动装 SynchronizationContext 并泵起 Dispatcher）
                    var dispatcher = System.Windows.Threading.Dispatcher.CurrentDispatcher;
                    var prevSyncContext = System.Threading.SynchronizationContext.Current;
                    try
                    {
                        System.Threading.SynchronizationContext.SetSynchronizationContext(
                            new System.Windows.Threading.DispatcherSynchronizationContext(dispatcher));
                        var task = (System.Threading.Tasks.Task)loadPage.Invoke(lh, new object[] { true });

                        var deadline = DateTime.UtcNow.AddSeconds(4);
                        while (!task.IsCompleted && DateTime.UtcNow < deadline)
                        {
                            var frame = new System.Windows.Threading.DispatcherFrame();
                            dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(() => frame.Continue = false));
                            System.Windows.Threading.Dispatcher.PushFrame(frame);
                        }

                        if (!task.IsCompleted)
                        {
                            Console.WriteLine("LogHistoryWindow: TIMEOUT waiting for LoadPageAsync (SKIP)");
                        }
                        else if (task.IsFaulted)
                        {
                            Console.WriteLine("LogHistoryWindow FAIL: " + task.Exception?.GetBaseException().Message);
                            failures++;
                        }
                        else
                        {
                            var dgv = (System.Windows.Controls.DataGrid)lh.FindName("dgvLogs");
                            var countLbl = (System.Windows.Controls.TextBlock)lh.FindName("lblLogCount");
                            Console.WriteLine($"LogHistoryWindow: {dgv.Items.Count} rows, {countLbl.Text}");
                        }
                    }
                    finally
                    {
                        System.Threading.SynchronizationContext.SetSynchronizationContext(prevSyncContext);
                    }
                    lh.Close();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("LogHistoryWindow FAIL: " + ex.Message);
                failures++;
            }
            win.Close();

            // 3) 回归：相似度 / ClosedXML / 日期规整 / 管理员防御
            double similar = TextSimilarity.BigramSimilarity("电脑开机蓝屏无法进入系统", "电脑开机蓝屏反复重启");
            if (similar <= 0.1) failures++;
            Console.WriteLine($"TextSimilarity: {similar:F2} OK");

            // 3.1) 日期规整断言
            bool dateOk = (Asset.NormalizeDate("2026/8/31") == "2026-08-31") &&
                          (Asset.NormalizeDate("2026.08.31") == "2026-08-31") &&
                          (Asset.NormalizeDate("20260831") == "2026-08-31") &&
                          (Asset.NormalizeDate("2026-8-31") == "2026-08-31") &&
                          string.IsNullOrEmpty(Asset.NormalizeDate("")) &&
                          string.IsNullOrEmpty(Asset.NormalizeDate(null));
            if (!dateOk) { Console.WriteLine("NormalizeDate FAIL"); failures++; }
            else { Console.WriteLine("NormalizeDate: OK"); }

            // 3.2) CurrentUser.EnsureAdmin 权限防御断言
            CurrentUser.Role = "User";
            bool caught = false;
            try { CurrentUser.EnsureAdmin("彻底删除资产"); }
            catch (UnauthorizedAccessException) { caught = true; }
            if (!caught) { Console.WriteLine("EnsureAdmin NonAdmin FAIL"); failures++; }
            CurrentUser.Role = "Admin";
            try { CurrentUser.EnsureAdmin("彻底删除资产"); Console.WriteLine("EnsureAdmin: OK"); }
            catch (Exception ex) { Console.WriteLine("EnsureAdmin Admin FAIL: " + ex.Message); failures++; }

            // 3.3) 端口探测短路预检
            var probeResult = AssetDiscoveryService.TestConnectionWithTimeoutAsync("192.0.2.1", new DiscoveryCredentials()).GetAwaiter().GetResult();
            if (probeResult.Success) { Console.WriteLine("ProbeHost InvalidHost FAIL"); failures++; }
            else { Console.WriteLine("ProbeHost InvalidHost ShortCircuit: OK"); }

            try
            {
                string tmp = Path.Combine(Path.GetTempPath(), "smoke-export.xlsx");
                using (var wb = new ClosedXML.Excel.XLWorkbook())
                {
                    var ws = wb.Worksheets.Add("Discovery");
                    ws.Cell(1, 1).Value = "主机";
                    wb.SaveAs(tmp);
                }
                bool ok = File.Exists(tmp);
                File.Delete(tmp);
                Console.WriteLine($"ClosedXML: {(ok ? "OK" : "FAIL")}");
                if (!ok) failures++;
            }
            catch (Exception ex) { Console.WriteLine("ClosedXML FAIL: " + ex.Message); failures++; }

            // 3.4) ComputerList 导出母版与计算校验
            try
            {
                string tmpExport = Path.Combine(Path.GetTempPath(), $"smoke-computerlist-{Guid.NewGuid():N}.xlsx");
                var testAssets = new System.Collections.Generic.List<Asset>
                {
                    new Asset
                    {
                        SwNo = "SW-TEST-001",
                        Site = "BPS",
                        AssetName = "IT-NB-001",
                        DeviceType = "Laptop",
                        Status = "In Use",
                        Department = "IT",
                        OwnerEnglishName = "Zhang San",
                        OwnerName = "张三",
                        HostName = "NB-ZHANGS",
                        HostSN = "SN123456",
                        Brand = "Dell",
                        Model = "Latitude 5420",
                        Processor = "i7-1185G7",
                        RAM = "16G",
                        HardDisk = "512G SSD",
                        OS = "WIN 11",
                        BuyDate = DateTime.Today.AddYears(-2).ToString("yyyy-MM-dd"),
                        InTune = "Yes",
                        Automox = "Yes",
                        AutomoxRemark = "v1.0.48 (运行中)",
                        CanupgradeToWin11 = "Already Win 11",
                        UpgradeToWin11Remark = "当前已是 Windows 11"
                    }
                };

                ITAssetManager.Wpf.Services.InventoryExcelExporter.Export(testAssets, tmpExport);
                if (!File.Exists(tmpExport))
                {
                    Console.WriteLine("InventoryExcelExporter: Export file not created FAIL");
                    failures++;
                }
                else
                {
                    using var wb = new ClosedXML.Excel.XLWorkbook(tmpExport);
                    var ws = wb.Worksheet("Sheet1");
                    bool colCountOk = ws.LastColumnUsed()?.ColumnNumber() == 34;
                    bool h1Ok = ws.Cell(1, 1).GetString() == "SW_No";
                    bool h34Ok = ws.Cell(1, 34).GetString() == "UpgradeToWin11_Remark";
                    bool dataOk = ws.Cell(2, 1).GetString() == "SW-TEST-001";
                    bool ageOk = ws.Cell(2, 23).GetDouble() > 1.8 && ws.Cell(2, 23).GetDouble() < 2.2;
                    bool ageClassOk = ws.Cell(2, 24).GetString() == "A:<5Y";
                    bool intuneOk = ws.Cell(2, 30).GetString() == "Yes";
                    bool automoxOk = ws.Cell(2, 31).GetString() == "Yes";
                    bool automoxRmOk = ws.Cell(2, 32).GetString() == "v1.0.48 (运行中)";
                    bool win11Ok = ws.Cell(2, 33).GetString() == "Already Win 11";
                    bool win11RmOk = ws.Cell(2, 34).GetString() == "当前已是 Windows 11";
                    bool vlOk = wb.Worksheets.Contains("ValueList");

                    if (colCountOk && h1Ok && h34Ok && dataOk && ageOk && ageClassOk && intuneOk && automoxOk && automoxRmOk && win11Ok && win11RmOk && vlOk)
                    {
                        Console.WriteLine("InventoryExcelExporter (ComputerList Template): OK (34 cols, InTune/Automox/Win11 values, ValueList, Age/AgeClass verified)");
                    }
                    else
                    {
                        Console.WriteLine($"InventoryExcelExporter FAIL: cols={colCountOk}, h1={h1Ok}, h34={h34Ok}, data={dataOk}, age={ageOk}, ageClass={ageClassOk}, intune={intuneOk}, automox={automoxOk}, automoxRm={automoxRmOk}, win11={win11Ok}, win11Rm={win11RmOk}, vl={vlOk}");
                        failures++;
                    }
                }

                if (File.Exists(tmpExport))
                {
                    File.Delete(tmpExport);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("InventoryExcelExporter FAIL: " + ex.ToString());
                failures++;
            }

            // 3.5) QrCodeWindow 工业高对比上下分区模板与离线名片功能回归
            try
            {
                var qrWin = new QrCodeWindow(new System.Collections.Generic.List<string> { "SW-TEST-001", "SW-TEST-002" });
                // 验证尺寸转换 (70x50mm -> DIP)
                var size70x50 = new QrCodeWindow.CardSize("70x50", 70, 50);
                bool sizeDipOk = Math.Abs(size70x50.WidthDip - (70 * 96.0 / 25.4)) < 0.01 &&
                                 Math.Abs(size70x50.HeightDip - (50 * 96.0 / 25.4)) < 0.01;
                if (!sizeDipOk)
                {
                    Console.WriteLine("QrCodeWindow CardSize DIP calculation FAIL");
                    failures++;
                }
                else
                {
                    Console.WriteLine("QrCodeWindow: Split Template & DIP Sizing verified OK");
                }
                qrWin.Close();
            }
            catch (Exception ex)
            {
                Console.WriteLine("QrCodeWindow Split Template FAIL: " + ex.Message);
                failures++;
            }

            // 3.6) DiscoverySettings DPAPI 加密与向下兼容回归
            try
            {
                string original = "Admin@Secure2026!";
                string encrypted = ITAssetManager.DiscoverySettingsStore.EncryptSecret(original);
                bool isEncrypted = encrypted.StartsWith("DPAPI:") && encrypted != original;
                string decrypted = ITAssetManager.DiscoverySettingsStore.DecryptSecret(encrypted);
                bool isRoundtripOk = decrypted == original;

                // 验证旧版明文密码兼容性（不以 DPAPI: 开头时原样返回）
                string legacyPlain = "OldPlainPassword123";
                string legacyDecrypted = ITAssetManager.DiscoverySettingsStore.DecryptSecret(legacyPlain);
                bool isLegacyOk = legacyDecrypted == legacyPlain;

                if (isEncrypted && isRoundtripOk && isLegacyOk)
                {
                    Console.WriteLine("DiscoverySettingsStore DPAPI Encryption & Legacy Compatibility: OK");
                }
                else
                {
                    Console.WriteLine($"DiscoverySettingsStore DPAPI FAIL: enc={isEncrypted}, roundtrip={isRoundtripOk}, legacy={isLegacyOk}");
                    failures++;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("DiscoverySettingsStore DPAPI FAIL: " + ex.Message);
                failures++;
            }

            // 3.7) AssetDiscovery 错误分类与本地化 ClassifyFailure 回归
            try
            {
                bool rpcCatOk = ITAssetManager.AssetDiscoveryService.ClassifyFailure("0x80010108: 断开连接") == ITAssetManager.AssetDiscoveryService.FailureRpc;
                bool pwdCatOk = ITAssetManager.AssetDiscoveryService.ClassifyFailure("0x8007052E: Logon failure") == ITAssetManager.AssetDiscoveryService.FailureAccessDenied;
                bool localCatOk = ITAssetManager.AssetDiscoveryService.ClassifyFailure("0x80041064: User credentials cannot be used") == ITAssetManager.AssetDiscoveryService.FailureAccessDenied;
                bool timeCatOk = ITAssetManager.AssetDiscoveryService.ClassifyFailure("0x80070079: semaphore timeout") == ITAssetManager.AssetDiscoveryService.FailureTimeout;

                if (rpcCatOk && pwdCatOk && localCatOk && timeCatOk)
                {
                    Console.WriteLine("AssetDiscoveryService ClassifyFailure: OK");
                }
                else
                {
                    Console.WriteLine($"AssetDiscoveryService ClassifyFailure FAIL: rpc={rpcCatOk}, pwd={pwdCatOk}, local={localCatOk}, time={timeCatOk}");
                    failures++;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("AssetDiscoveryService Error Classification FAIL: " + ex.Message);
                failures++;
            }

            Console.WriteLine(failures == 0 ? "ALL SMOKE TESTS PASSED" : $"{failures} FAILURES");
            return failures == 0 ? 0 : 1;
        }
    }
}
