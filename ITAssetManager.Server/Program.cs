using ITAssetManager;
using ITAssetManager.Server.Services;

// ============================================================================
// IT 资产 Agent 上报接收服务（GPO + 本地 Agent 混合采集架构的服务端）
//
// 职责：接收域内各客户端 Agent 本地采集后的 HTTP POST 上报，
//       原始 JSON 落 Agent_Reports 暂存表；台账中已有机器（序列号/主机名匹配）
//       自动刷新动态字段与 Agent 心跳，新机器留待 WPF Agent 控制台人工审核入库。
//
// 数据库连接：复用核心库 SqlHelper 现有机制——本服务 App.config 已开启
//       AllowLocalPlaintextConnStr=true，部署时在程序目录放置 DbConnStr.local.txt。
// ============================================================================

// 内容根固定为程序目录：无论从何处启动（dotnet run / 双击 exe / 服务宿主），
// appsettings.json（AgentToken/AgentPort）都能被正确加载，避免“换个目录启动令牌校验就失效”。
// 注意：必须在 CreateBuilder 时经 WebApplicationOptions 指定，事后改 Host 不影响引导配置加载。
WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory
});

// 监听端口：默认 5188（appsettings.json 的 AgentPort 可改；域内客户端防火墙默认放行出站，无需额外配置）
int port = builder.Configuration.GetValue("AgentPort", 5188);
builder.WebHost.ConfigureKestrel(options => options.ListenAnyIP(port));

builder.Services.AddSingleton<AgentReportService>();
builder.Services.AddSingleton<AssetRepository>();
builder.Services.AddSingleton<InventoryRepository>();
builder.Services.AddSingleton<CachedAssetService>();
builder.Services.AddSingleton<EdgeProbeRepository>();
builder.Services.AddSingleton<EdgeProbeService>();
builder.Services.AddSingleton<CiRelationshipRepository>();
builder.Services.AddSingleton<CiRelationshipService>();
builder.Services.AddSingleton<ScheduledDiscoveryHostedService>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<ScheduledDiscoveryHostedService>());

WebApplication app = builder.Build();

// 后台服务端上下文：赋予受控 System 角色，使共享仓储层的 Fail-Closed RBAC 在服务端定时/上报管线内正常工作
CurrentUser.Username = "System";
CurrentUser.RealName = "ITAssetManager.Server";
CurrentUser.Role = "System";
CurrentUser.AssignedSite = "全部";

// 启动即幂等补齐数据库结构（老库自动补 Agent_Reports 表与 Agent_LastSeen 列，不动已有数据）
if (!DatabaseInitializer.EnsureDatabase())
{
    app.Logger.LogError("数据库初始化失败：请检查程序目录下 DbConnStr.local.txt 连接串是否正确。");
}

// 共享令牌：Agent 与部署脚本内置同一令牌（内网场景）；留空则不校验（仅限隔离测试环境）
string expectedToken = builder.Configuration["AgentToken"] ?? string.Empty;

static bool IsTokenAuthorized(HttpRequest request, string expected)
{
    if (string.IsNullOrEmpty(expected)) return true;
    string headerToken = request.Headers["X-Agent-Token"].ToString();
    if (string.Equals(headerToken, expected, StringComparison.Ordinal)) return true;
    string queryToken = request.Query["token"].ToString();
    return string.Equals(queryToken, expected, StringComparison.Ordinal);
}

// 连通性探测：Agent 上报前/部署排错用
app.MapGet("/api/health", () => Results.Ok(new
{
    status = "ok",
    service = "ITAssetManager.Server",
    time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
}));

// 后台定时无头巡检状态查询与手动触发 API
app.MapGet("/api/discovery/status", (HttpRequest request, ScheduledDiscoveryHostedService daemon) =>
{
    if (!IsTokenAuthorized(request, expectedToken))
        return Results.Json(new { error = "令牌无效" }, statusCode: 401);

    var (isRunning, lastRun, summary) = daemon.GetStatus();
    return Results.Ok(new
    {
        isRunning,
        lastRun = lastRun == DateTime.MinValue ? "从未执行" : lastRun.ToString("yyyy-MM-dd HH:mm:ss"),
        schedule = daemon.ScheduleDisplay,
        summary
    });
});

app.MapPost("/api/discovery/trigger", async (HttpRequest request, ScheduledDiscoveryHostedService daemon) =>
{
    if (!IsTokenAuthorized(request, expectedToken))
        return Results.Json(new { error = "令牌无效" }, statusCode: 401);

    string msg = await daemon.TriggerManualRunAsync();
    return Results.Ok(new { message = msg });
});

// Agent 采集上报入口：令牌校验 → 落暂存表 → 已知资产自动刷新
app.MapPost("/api/agent/report", async (HttpRequest request, AgentReportService service) =>
{
    if (!IsTokenAuthorized(request, expectedToken))
    {
        return Results.Json(new { error = "令牌无效" }, statusCode: 401);
    }

    string body;
    using (StreamReader reader = new StreamReader(request.Body))
    {
        body = await reader.ReadToEndAsync();
    }

    if (string.IsNullOrWhiteSpace(body))
    {
        return Results.BadRequest(new { error = "请求体为空" });
    }

    string sourceIp = request.HttpContext.Connection.RemoteIpAddress?.ToString() ?? string.Empty;

    try
    {
        (bool ok, string message) = await service.HandleReportAsync(body, sourceIp);
        return ok ? Results.Ok(new { result = message }) : Results.BadRequest(new { error = message });
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "处理 Agent 上报失败（来源 {SourceIp}）", sourceIp);
        return Results.Problem("服务端处理异常：" + ex.Message);
    }
});

// ============================================================================
// 移动端轻量扫码盘点 API 与自适应 Web 门户
// ============================================================================

app.MapGet("/api/inventory/tasks", async (HttpRequest request, InventoryRepository invRepo) =>
{
    if (!IsTokenAuthorized(request, expectedToken))
        return Results.Json(new { error = "令牌无效" }, statusCode: 401);

    var dt = await invRepo.GetTasksAsync();
    var list = new List<object>();
    foreach (System.Data.DataRow r in dt.Rows)
    {
        list.Add(new
        {
            taskId = Convert.ToInt32(r["Task_ID"]),
            taskName = r["Task_Name"]?.ToString() ?? "",
            status = r["STATUS"]?.ToString() ?? "",
            createdAt = r["Created_At"]?.ToString() ?? "",
            totalAssets = Convert.ToInt32(r["Total_Assets"]),
            checkedAssets = Convert.ToInt32(r["Checked_Assets"])
        });
    }
    return Results.Ok(list);
});

app.MapGet("/api/inventory/asset/{swNo}", async (HttpRequest request, string swNo, AssetRepository assetRepo) =>
{
    if (!IsTokenAuthorized(request, expectedToken))
        return Results.Json(new { error = "令牌无效" }, statusCode: 401);

    var asset = await assetRepo.GetAssetBySwNoAsync(swNo);
    if (asset == null) return Results.NotFound(new { error = "未找到该资产编号" });
    return Results.Ok(new
    {
        swNo = asset.SwNo,
        brand = asset.Brand,
        model = asset.Model,
        ownerName = asset.OwnerName,
        department = asset.Department,
        site = asset.Site,
        floor = asset.Floor,
        status = asset.Status,
        hostSN = asset.HostSN,
        hostName = asset.HostName,
        buyDate = asset.BuyDate,
        buyPrice = asset.BuyPrice,
        netBookValue = asset.NetBookValue
    });
});

app.MapPost("/api/inventory/scan", async (HttpRequest request, InventoryRepository invRepo, AssetRepository assetRepo) =>
{
    if (!IsTokenAuthorized(request, expectedToken))
        return Results.Json(new { error = "令牌无效" }, statusCode: 401);

    using var reader = new StreamReader(request.Body);
    var body = await reader.ReadToEndAsync();
    if (string.IsNullOrWhiteSpace(body)) return Results.BadRequest(new { error = "请求体为空" });

    using var doc = System.Text.Json.JsonDocument.Parse(body);
    var root = doc.RootElement;
    int taskId = root.GetProperty("taskId").GetInt32();
    string swNo = root.GetProperty("swNo").GetString() ?? "";
    string op = root.TryGetProperty("operatorName", out var opElem) ? opElem.GetString() ?? "Mobile" : "Mobile";
    bool isProfit = root.TryGetProperty("isProfit", out var prElem) && prElem.GetBoolean();
    string newOwner = root.TryGetProperty("newOwner", out var oElem) ? oElem.GetString() ?? "" : "";
    string newDept = root.TryGetProperty("newDept", out var dElem) ? dElem.GetString() ?? "" : "";

    if (taskId <= 0 || string.IsNullOrWhiteSpace(swNo))
        return Results.BadRequest(new { error = "参数不完整" });

    if (isProfit)
    {
        bool ok = await invRepo.AddProfitAssetAsync(taskId, swNo, op);
        return ok ? Results.Ok(new { success = true, message = "盘盈登记成功" }) : Results.BadRequest(new { error = "盘盈登记失败" });
    }

    bool inTask = await invRepo.IsAssetInTaskAsync(taskId, swNo);
    if (!inTask)
    {
        // 自动识别为盘盈并登记
        bool pOk = await invRepo.AddProfitAssetAsync(taskId, swNo, op);
        return Results.Ok(new { success = true, isProfit = true, message = "该资产不在任务列表中，已自动标记为【盘盈】入库" });
    }

    bool markOk = await invRepo.MarkInventoriedAsync(taskId, swNo, op);
    if (!string.IsNullOrWhiteSpace(newOwner) || !string.IsNullOrWhiteSpace(newDept))
    {
        await invRepo.CorrectOwnerAndDeptAsync(swNo, newOwner, newDept, op);
    }
    return markOk ? Results.Ok(new { success = true, message = "盘点成功" }) : Results.BadRequest(new { error = "盘点标记失败" });
});

// 托管轻量自适应 H5 移动扫码端
app.MapGet("/mobile/inventory", () =>
{
    string html = """
    <!DOCTYPE html>
    <html lang="zh-CN">
    <head>
      <meta charset="UTF-8">
      <meta name="viewport" content="width=device-width, initial-scale=1.0, maximum-scale=1.0, user-scalable=no">
      <title>IT资产移动扫码盘点</title>
      <style>
        :root { --primary: #2563eb; --primary-hover: #1d4ed8; --bg: #0f172a; --card: #1e293b; --border: #334155; --text: #f8fafc; --muted: #94a3b8; --green: #10b981; --red: #ef4444; --yellow: #f59e0b; }
        * { box-sizing: border-box; margin: 0; padding: 0; font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, sans-serif; }
        body { background: var(--bg); color: var(--text); padding: 16px; min-height: 100vh; }
        .header { display: flex; align-items: center; justify-content: space-between; padding-bottom: 12px; border-bottom: 1px solid var(--border); margin-bottom: 16px; }
        .title { font-size: 18px; font-weight: 700; color: #38bdf8; display: flex; align-items: center; gap: 8px; }
        .badge { background: #0369a1; color: #e0f2fe; padding: 3px 8px; border-radius: 999px; font-size: 12px; }
        .card { background: var(--card); border: 1px solid var(--border); border-radius: 12px; padding: 16px; margin-bottom: 16px; }
        label { display: block; font-size: 13px; color: var(--muted); margin-bottom: 6px; }
        select, input { width: 100%; background: #0f172a; border: 1px solid var(--border); border-radius: 8px; color: var(--text); padding: 10px 12px; font-size: 15px; outline: none; margin-bottom: 12px; }
        select:focus, input:focus { border-color: var(--primary); }
        .scan-box { display: flex; gap: 8px; margin-bottom: 12px; }
        .scan-input { flex: 1; margin-bottom: 0; }
        .btn { border: none; border-radius: 8px; padding: 10px 16px; font-size: 15px; font-weight: 600; cursor: pointer; transition: 0.15s ease; display: inline-flex; align-items: center; justify-content: center; gap: 6px; }
        .btn-primary { background: var(--primary); color: #fff; width: 100%; }
        .btn-camera { background: #0284c7; color: #fff; padding: 0 16px; white-space: nowrap; }
        .btn-success { background: var(--green); color: #fff; flex: 1; }
        .btn-warning { background: var(--yellow); color: #fff; flex: 1; }
        .btn-group { display: flex; gap: 10px; margin-top: 12px; }
        .asset-info { background: #0f172a; border-radius: 8px; padding: 12px; border: 1px solid var(--border); }
        .row { display: flex; justify-content: space-between; padding: 6px 0; border-bottom: 1px solid #1e293b; font-size: 14px; }
        .row:last-child { border-bottom: none; }
        .row .k { color: var(--muted); }
        .row .v { font-weight: 500; color: #f1f5f9; }
        .toast { position: fixed; bottom: 20px; left: 50%; transform: translateX(-50%); background: #1e293b; color: #fff; padding: 10px 20px; border-radius: 999px; border: 1px solid var(--border); font-size: 14px; box-shadow: 0 10px 25px rgba(0,0,0,0.5); opacity: 0; pointer-events: none; transition: 0.3s; z-index: 1000; }
        .toast.show { opacity: 1; }
        #videoContainer { display: none; margin-top: 10px; border-radius: 8px; overflow: hidden; background: #000; position: relative; }
        #cameraVideo { width: 100%; height: 220px; object-fit: cover; }
        .close-camera { position: absolute; top: 8px; right: 8px; background: rgba(0,0,0,0.6); color: #fff; border: none; border-radius: 50%; width: 32px; height: 32px; cursor: pointer; }
      </style>
    </head>
    <body>
      <div class="header">
        <div class="title">📦 IT资产移动盘点</div>
        <div class="badge" id="onlineBadge">在线联机</div>
      </div>

      <div class="card">
        <label>选择进行中的盘点任务：</label>
        <select id="taskSelect"><option value="">正在加载盘点任务...</option></select>
        
        <label>操作员登记名：</label>
        <input type="text" id="operatorName" value="IT运维员" placeholder="请输入盘点人姓名">

        <label>资产编号 / 条码扫描：</label>
        <div class="scan-box">
          <input type="text" id="swInput" class="scan-input" placeholder="输入或扫描资产编号 (如 SW-001)" autofocus>
          <button class="btn btn-camera" id="btnCamera">📷 相机扫码</button>
        </div>

        <div id="videoContainer">
          <button class="close-camera" id="btnCloseCamera">✕</button>
          <video id="cameraVideo" playsinline></video>
        </div>

        <button class="btn btn-primary" id="btnQuery">🔍 检索资产</button>
      </div>

      <div class="card" id="cardResult" style="display:none;">
        <label style="color:#38bdf8; font-weight:600;">资产比对与现场核实：</label>
        <div class="asset-info" id="assetDetails"></div>

        <div style="margin-top:12px;">
          <label>现场实际使用人 (如有变动请修改)：</label>
          <input type="text" id="actualUser" placeholder="保持原使用人或输入新使用人">
          <label>现场实际部门：</label>
          <input type="text" id="actualDept" placeholder="保持原部门或输入新部门">
        </div>

        <div class="btn-group">
          <button class="btn btn-success" id="btnConfirmNormal">✅ 确认盘点 (正常)</button>
          <button class="btn btn-warning" id="btnConfirmProfit">⚠️ 登记盘盈</button>
        </div>
      </div>

      <div class="toast" id="toast"></div>

      <script>
        const taskSelect = document.getElementById('taskSelect');
        const swInput = document.getElementById('swInput');
        const btnQuery = document.getElementById('btnQuery');
        const cardResult = document.getElementById('cardResult');
        const assetDetails = document.getElementById('assetDetails');
        const actualUser = document.getElementById('actualUser');
        const actualDept = document.getElementById('actualDept');
        const btnConfirmNormal = document.getElementById('btnConfirmNormal');
        const btnConfirmProfit = document.getElementById('btnConfirmProfit');
        const btnCamera = document.getElementById('btnCamera');
        const videoContainer = document.getElementById('videoContainer');
        const cameraVideo = document.getElementById('cameraVideo');
        const btnCloseCamera = document.getElementById('btnCloseCamera');
        const toastEl = document.getElementById('toast');
        let currentAsset = null;
        let mediaStream = null;

        function showToast(msg) {
          toastEl.innerText = msg;
          toastEl.classList.add('show');
          if (navigator.vibrate) navigator.vibrate(100);
          setTimeout(() => toastEl.classList.remove('show'), 2500);
        }

        const urlToken = new URLSearchParams(window.location.search).get('token') || '';
        function authHeaders(extra = {}) {
          return urlToken ? { ...extra, 'X-Agent-Token': urlToken } : extra;
        }

        async function loadTasks() {
          try {
            const res = await fetch('/api/inventory/tasks', { headers: authHeaders() });
            if (res.status === 401) {
              taskSelect.innerHTML = '<option value="">未授权：请在 URL 附加 ?token=...</option>';
              return;
            }
            const data = await res.json();
            taskSelect.innerHTML = '';
            if (data.length === 0) {
              taskSelect.innerHTML = '<option value="">暂无进行中的盘点任务</option>';
              return;
            }
            data.forEach(t => {
              const opt = document.createElement('option');
              opt.value = t.taskId;
              opt.innerText = `${t.taskName} (${t.checkedAssets}/${t.totalAssets} 已盘) [${t.status}]`;
              taskSelect.appendChild(opt);
            });
          } catch (e) {
            taskSelect.innerHTML = '<option value="">加载失败，请检查服务连接</option>';
          }
        }

        async function queryAsset(sw) {
          if (!sw) return showToast('请输入资产编号');
          try {
            const res = await fetch('/api/inventory/asset/' + encodeURIComponent(sw.trim()), { headers: authHeaders() });
            if (!res.ok) {
              currentAsset = { swNo: sw.trim() };
              assetDetails.innerHTML = `<div style="color:#f87171; padding:8px 0;">未在台账中查询到 [${sw}]。可现场登记为盘盈。</div>`;
              actualUser.value = '';
              actualDept.value = '';
              cardResult.style.display = 'block';
              return;
            }
            const a = await res.json();
            currentAsset = a;
            assetDetails.innerHTML = `
              <div class="row"><span class="k">资产编号</span><span class="v" style="color:#38bdf8">${a.swNo}</span></div>
              <div class="row"><span class="k">设备型号</span><span class="v">${a.brand || ''} ${a.model || ''}</span></div>
              <div class="row"><span class="k">当前责任人</span><span class="v">${a.ownerName || '闲置/未分配'}</span></div>
              <div class="row"><span class="k">使用部门</span><span class="v">${a.department || '-'}</span></div>
              <div class="row"><span class="k">存放厂区/楼层</span><span class="v">${a.site || ''} ${a.floor || ''}</span></div>
              <div class="row"><span class="k">资产状态</span><span class="v">${a.status || '-'}</span></div>
              <div class="row"><span class="k">账面净值</span><span class="v">¥ ${a.netBookValue ? a.netBookValue.toFixed(2) : '0.00'}</span></div>
            `;
            actualUser.value = a.ownerName || '';
            actualDept.value = a.department || '';
            cardResult.style.display = 'block';
            cardResult.scrollIntoView({ behavior: 'smooth' });
          } catch(e) {
            showToast('检索异常：' + e.message);
          }
        }

        async function submitScan(isProfit) {
          const taskId = parseInt(taskSelect.value);
          if (!taskId) return showToast('请先选择有效盘点任务');
          if (!currentAsset || !currentAsset.swNo) return showToast('无待盘点资产');
          const payload = {
            taskId: taskId,
            swNo: currentAsset.swNo,
            operatorName: document.getElementById('operatorName').value.trim() || 'Mobile',
            isProfit: isProfit,
            newOwner: actualUser.value.trim(),
            newDept: actualDept.value.trim()
          };
          try {
            const res = await fetch('/api/inventory/scan', {
              method: 'POST',
              headers: authHeaders({ 'Content-Type': 'application/json' }),
              body: JSON.stringify(payload)
            });
            const data = await res.json();
            if (res.ok) {
              showToast('🎉 ' + data.message);
              cardResult.style.display = 'none';
              swInput.value = '';
              swInput.focus();
              loadTasks(); // 刷新进度
            } else {
              showToast('❌ ' + (data.error || '提交失败'));
            }
          } catch(e) {
            showToast('网络提交异常：' + e.message);
          }
        }

        btnQuery.onclick = () => queryAsset(swInput.value);
        swInput.onkeydown = (e) => { if (e.key === 'Enter') queryAsset(swInput.value); };
        btnConfirmNormal.onclick = () => submitScan(false);
        btnConfirmProfit.onclick = () => submitScan(true);

        btnCamera.onclick = async () => {
          if (!navigator.mediaDevices || !navigator.mediaDevices.getUserMedia) {
            return alert('当前浏览器环境不支持调用摄像头（请在 HTTPS 或局域网下使用）');
          }
          videoContainer.style.display = 'block';
          try {
            mediaStream = await navigator.mediaDevices.getUserMedia({ video: { facingMode: 'environment' } });
            cameraVideo.srcObject = mediaStream;
            cameraVideo.play();
            if ('BarcodeDetector' in window) {
              const detector = new BarcodeDetector({ formats: ['code_128', 'qr_code', 'ean_13'] });
              const interval = setInterval(async () => {
                if (videoContainer.style.display === 'none') { clearInterval(interval); return; }
                try {
                  const codes = await detector.detect(cameraVideo);
                  if (codes.length > 0) {
                    clearInterval(interval);
                    stopCamera();
                    swInput.value = codes[0].rawValue;
                    queryAsset(codes[0].rawValue);
                  }
                } catch(e) {}
              }, 400);
            }
          } catch(e) {
            alert('打开摄像头失败：' + e.message);
            videoContainer.style.display = 'none';
          }
        };

        function stopCamera() {
          if (mediaStream) {
            mediaStream.getTracks().forEach(t => t.stop());
            mediaStream = null;
          }
          videoContainer.style.display = 'none';
        }
        btnCloseCamera.onclick = stopCamera;

        loadTasks();
      </script>
    </body>
    </html>
    """;
    return Results.Content(html, "text/html; charset=utf-8");
});

// ============================================================================
// 1. 服务化数据中台 API (CQRS 读写分离高速缓存)
// ============================================================================
app.MapGet("/api/assets/summary", async (CachedAssetService cacheService) =>
{
    var summary = await cacheService.GetCachedKpiSummaryAsync();
    return Results.Ok(summary);
});

app.MapGet("/api/assets", async (AssetRepository assetRepo, string? site, string? dept, string? search, int offset = 0, int pageSize = 50) =>
{
    var list = await assetRepo.GetFilteredAssetListAsync(site ?? "", dept ?? "", "", "", true, search ?? "", false, offset, pageSize);
    return Results.Ok(list);
});

// ============================================================================
// 2. 分布式边缘探针网络 API (Edge Probe Telemetry & Central Orchestration)
// ============================================================================
app.MapGet("/api/probes", async (EdgeProbeService probeService) =>
{
    var probes = await probeService.GetProbeNodesAsync();
    return Results.Ok(probes);
});

app.MapPost("/api/probes/heartbeat", async (EdgeProbeHeartbeatPayload payload, EdgeProbeService probeService) =>
{
    bool ok = await probeService.RecordProbeHeartbeatAsync(payload);
    return ok ? Results.Ok(new { success = true }) : Results.BadRequest(new { error = "心跳记录失败" });
});

app.MapPost("/api/probes/telemetry", async (EdgeProbeTelemetryPayload telemetry, EdgeProbeService probeService) =>
{
    var res = await probeService.IngestProbeTelemetryAsync(telemetry);
    return Results.Ok(new { total = res.Total, added = res.NewCount, updated = res.UpdatedCount });
});

// ============================================================================
// 3. 企业级 CMDB 配置项拓扑关联与故障影响面推演 API
// ============================================================================
app.MapGet("/api/cmdb/relations", async (CiRelationshipService cmdbService) =>
{
    var list = await cmdbService.GetAllRelationshipsAsync();
    return Results.Ok(list);
});

app.MapGet("/api/cmdb/impact/{swNo}", async (string swNo, CiRelationshipService cmdbService) =>
{
    var report = await cmdbService.AnalyzeFailureImpactAsync(swNo);
    return Results.Ok(report);
});

app.MapPost("/api/cmdb/relations", async (CiRelationship rel, CiRelationshipService cmdbService) =>
{
    bool ok = await cmdbService.CreateRelationshipAsync(rel);
    return ok ? Results.Ok(new { success = true }) : Results.BadRequest(new { error = "创建关联失败" });
});

app.MapDelete("/api/cmdb/relations/{relationId:int}", async (int relationId, CiRelationshipService cmdbService) =>
{
    bool ok = await cmdbService.DeleteRelationshipAsync(relationId);
    return ok ? Results.Ok(new { success = true }) : Results.BadRequest(new { error = "删除关联失败" });
});

app.Logger.LogInformation("Agent 上报接收服务已启动，监听端口 {Port}", port);
app.Run();
