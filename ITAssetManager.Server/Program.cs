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

// 共享令牌：Agent 与部署脚本内置同一令牌（内网场景）；采用恒定时间比对防计时侧信道，严禁留空放行
string expectedToken = (builder.Configuration["AgentToken"] ?? string.Empty).Trim();
if (string.IsNullOrEmpty(expectedToken))
{
    app.Logger.LogWarning("AgentToken 未配置！所有受保护 API 将按 Fail-Closed 策略拒绝访问，请在 appsettings.json 中设置强令牌。");
}

static bool IsTokenAuthorized(HttpRequest request, string expected)
{
    if (string.IsNullOrEmpty(expected)) return false;

    string provided = request.Headers["X-Agent-Token"].ToString();
    if (string.IsNullOrEmpty(provided))
    {
        string auth = request.Headers.Authorization.ToString();
        if (auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            provided = auth.Substring("Bearer ".Length).Trim();
    }
    if (string.IsNullOrEmpty(provided))
    {
        provided = request.Query["token"].ToString();
    }
    if (string.IsNullOrEmpty(provided)) return false;

    byte[] a = System.Text.Encoding.UTF8.GetBytes(provided);
    byte[] b = System.Text.Encoding.UTF8.GetBytes(expected);
    return a.Length == b.Length &&
           System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(a, b);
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
        return Results.Json(new { error = "令牌无效或未授权" }, statusCode: 401);

    var dt = await invRepo.GetTasksAsync();
    var list = new List<object>();
    foreach (System.Data.DataRow r in dt.Rows)
    {
        int totalAssets = dt.Columns.Contains("Total_Assets") && r["Total_Assets"] != DBNull.Value ? Convert.ToInt32(r["Total_Assets"]) : 0;
        int checkedAssets = dt.Columns.Contains("Checked_Assets") && r["Checked_Assets"] != DBNull.Value ? Convert.ToInt32(r["Checked_Assets"]) : 0;
        int surplusAssets = dt.Columns.Contains("Surplus_Assets") && r["Surplus_Assets"] != DBNull.Value ? Convert.ToInt32(r["Surplus_Assets"]) : 0;
        int missingAssets = dt.Columns.Contains("Missing_Assets") && r["Missing_Assets"] != DBNull.Value ? Convert.ToInt32(r["Missing_Assets"]) : 0;
        int pendingAssets = dt.Columns.Contains("Pending_Assets") && r["Pending_Assets"] != DBNull.Value ? Convert.ToInt32(r["Pending_Assets"]) : 0;
        string createdAt = dt.Columns.Contains("Created_At") && r["Created_At"] != DBNull.Value
            ? Convert.ToDateTime(r["Created_At"]).ToString("yyyy-MM-dd HH:mm")
            : "";

        list.Add(new
        {
            taskId = Convert.ToInt32(r["Task_ID"]),
            taskName = r["Task_Name"]?.ToString() ?? "",
            status = r["STATUS"]?.ToString() ?? "进行中",
            site = dt.Columns.Contains("Site") ? (r["Site"]?.ToString() ?? "全部") : "全部",
            createdAt,
            totalAssets,
            checkedAssets,
            surplusAssets,
            missingAssets,
            pendingAssets
        });
    }
    return Results.Ok(list);
});

app.MapGet("/api/inventory/asset/{swNo}", async (HttpRequest request, string swNo, InventoryRepository invRepo, AssetRepository assetRepo) =>
{
    if (!IsTokenAuthorized(request, expectedToken))
        return Results.Json(new { error = "令牌无效或未授权" }, statusCode: 401);

    string parsed = InventoryScanParser.ResolveSwNo(Uri.UnescapeDataString(swNo ?? string.Empty));
    if (string.IsNullOrWhiteSpace(parsed))
        return Results.BadRequest(new { error = "资产编号无效" });

    var asset = await assetRepo.GetAssetBySwNoAsync(parsed);
    if (asset == null)
    {
        string? resolvedBySn = await invRepo.ResolveSwNoBySerialAsync(parsed);
        if (!string.IsNullOrEmpty(resolvedBySn))
            asset = await assetRepo.GetAssetBySwNoAsync(resolvedBySn);
    }
    if (asset == null) return Results.NotFound(new { error = "未找到该资产编号", parsedSwNo = parsed });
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
        return Results.Json(new { error = "令牌无效或未授权" }, statusCode: 401);

    if (request.ContentLength.HasValue && request.ContentLength.Value > 65536)
        return Results.Json(new { error = "请求体过大" }, statusCode: 413);

    string body;
    using (var reader = new StreamReader(request.Body))
    {
        body = await reader.ReadToEndAsync();
    }
    if (string.IsNullOrWhiteSpace(body) || body.Length > 65536)
        return Results.BadRequest(new { error = "请求体为空或超出限制" });

    int taskId;
    string rawSwNo;
    string op;
    bool isProfit;
    string newOwner;
    string newDept;
    try
    {
        using var doc = System.Text.Json.JsonDocument.Parse(body);
        var root = doc.RootElement;
        if (!root.TryGetProperty("taskId", out var tidElem) || !tidElem.TryGetInt32(out taskId))
            return Results.BadRequest(new { error = "缺少有效的 taskId" });
        rawSwNo = root.TryGetProperty("swNo", out var swElem) ? (swElem.GetString() ?? "") : "";
        op = root.TryGetProperty("operatorName", out var opElem) ? (opElem.GetString() ?? "Mobile") : "Mobile";
        isProfit = root.TryGetProperty("isProfit", out var prElem) && prElem.ValueKind == System.Text.Json.JsonValueKind.True;
        newOwner = root.TryGetProperty("newOwner", out var oElem) ? (oElem.GetString() ?? "") : "";
        newDept = root.TryGetProperty("newDept", out var dElem) ? (dElem.GetString() ?? "") : "";
    }
    catch (System.Text.Json.JsonException)
    {
        return Results.BadRequest(new { error = "JSON 格式无效" });
    }

    string swNo = InventoryScanParser.ResolveSwNo(rawSwNo);
    if (taskId <= 0 || string.IsNullOrWhiteSpace(swNo))
        return Results.BadRequest(new { error = "参数不完整" });

    // 支持扫到序列号时反查规范资产编号
    string? canonical = await invRepo.ResolveSwNoBySerialAsync(swNo);
    if (!string.IsNullOrEmpty(canonical)) swNo = canonical;

    InventoryScanResult scanRes = isProfit
        ? await invRepo.ScanAssetAsync(taskId, swNo, op, allowAutoProfit: true, forceOverwrite: false)
        : await invRepo.ScanAssetAsync(taskId, swNo, op, allowAutoProfit: true, forceOverwrite: false);

    if (scanRes.Outcome == InventoryScanOutcome.TaskArchived)
        return Results.Json(new { error = scanRes.Message ?? "当前任务已归档锁定" }, statusCode: 409);
    if (scanRes.Outcome is InventoryScanOutcome.TaskNotFound or InventoryScanOutcome.OutOfScope)
        return Results.BadRequest(new { error = scanRes.Message ?? "盘点任务无效" });

    // 仅当责任人或部门相对台账发生真实变更时才回写并记履历（仓储层已做无变更短路与防清空保护）
    bool corrected = false;
    if (!string.IsNullOrWhiteSpace(newOwner) || !string.IsNullOrWhiteSpace(newDept))
    {
        corrected = await invRepo.CorrectOwnerAndDeptAsync(swNo, newOwner, newDept, op);
    }

    if (scanRes.Outcome == InventoryScanOutcome.AlreadyInventoried)
    {
        string suffix = corrected ? "（已同步更新责任人/部门）" : "";
        return Results.Ok(new
        {
            success = true,
            alreadyInventoried = true,
            swNo,
            message = (scanRes.Message ?? $"资产 {swNo} 先前已完成核验") + suffix
        });
    }

    if (scanRes.Outcome == InventoryScanOutcome.ProfitAdded)
    {
        return Results.Ok(new
        {
            success = true,
            isProfit = true,
            swNo,
            message = $"资产 {swNo} 不在原定清单中，已自动登记为【盘盈】"
        });
    }

    return Results.Ok(new
    {
        success = true,
        swNo,
        corrected,
        message = corrected ? $"资产 {swNo} 盘点成功并已同步修正归属" : $"资产 {swNo} 盘点核验成功"
    });
});

// 资产二维码直达路由（与 QrCodeWindow 生成的 /m/asset/{SwNo} 保持 100% 闭环，消除 404）
app.MapGet("/m/asset/{swNo}", (string swNo) =>
{
    string safeSwNo = InventoryScanParser.ResolveSwNo(Uri.UnescapeDataString(swNo ?? string.Empty));
    return Results.Redirect($"/mobile/inventory?swNo={Uri.EscapeDataString(safeSwNo)}");
});

// 托管轻量自适应 H5 移动扫码端（严格防 XSS：零 innerHTML 拼接 + CSP 响应头 + 防相机泄露 + 防重复提交）
app.MapGet("/mobile/inventory", (HttpContext ctx) =>
{
    ctx.Response.Headers["Content-Security-Policy"] =
        "default-src 'self'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; img-src 'self' data:; connect-src 'self'; frame-ancestors 'none'; base-uri 'self'";
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["Referrer-Policy"] = "no-referrer";

    string html = """
    <!DOCTYPE html>
    <html lang="zh-CN">
    <head>
      <meta charset="UTF-8">
      <meta name="viewport" content="width=device-width, initial-scale=1.0, maximum-scale=1.0, user-scalable=no">
      <title>IT 资产移动盘点</title>
      <style>
        :root { --primary: #2563eb; --primary-hover: #1d4ed8; --bg: #0b1120; --card: #131c31; --surface: #0f172a; --border: #24324a; --text: #f8fafc; --muted: #94a3b8; --green: #10b981; --red: #ef4444; --yellow: #f59e0b; --purple: #8b5cf6; }
        * { box-sizing: border-box; margin: 0; padding: 0; font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, sans-serif; }
        body { background: var(--bg); color: var(--text); padding: 16px; min-height: 100vh; max-width: 640px; margin: 0 auto; }
        .header { display: flex; align-items: center; justify-content: space-between; padding-bottom: 14px; border-bottom: 1px solid var(--border); margin-bottom: 16px; }
        .title { font-size: 18px; font-weight: 700; color: #f8fafc; letter-spacing: -0.01em; }
        .subtitle { font-size: 12px; color: var(--muted); margin-top: 2px; }
        .badge { background: rgba(16,185,129,0.16); color: #34d399; border: 1px solid rgba(16,185,129,0.35); padding: 4px 10px; border-radius: 999px; font-size: 12px; font-weight: 600; }
        .badge.warn { background: rgba(245,158,11,0.16); color: #fbbf24; border-color: rgba(245,158,11,0.35); }
        .card { background: var(--card); border: 1px solid var(--border); border-radius: 14px; padding: 16px; margin-bottom: 14px; }
        label { display: block; font-size: 12.5px; color: var(--muted); margin-bottom: 6px; font-weight: 600; }
        select, input { width: 100%; background: var(--surface); border: 1px solid var(--border); border-radius: 10px; color: var(--text); padding: 11px 12px; font-size: 15px; outline: none; margin-bottom: 12px; }
        select:focus, input:focus { border-color: var(--primary); }
        .scan-box { display: flex; gap: 8px; margin-bottom: 12px; }
        .scan-input { flex: 1; margin-bottom: 0; }
        .btn { border: none; border-radius: 10px; padding: 11px 16px; font-size: 14.5px; font-weight: 600; cursor: pointer; transition: opacity 0.15s ease; display: inline-flex; align-items: center; justify-content: center; gap: 6px; }
        .btn:disabled { opacity: 0.55; cursor: not-allowed; }
        .btn-primary { background: var(--primary); color: #fff; width: 100%; }
        .btn-camera { background: #1e293b; border: 1px solid var(--border); color: #e2e8f0; padding: 0 14px; white-space: nowrap; }
        .btn-success { background: var(--green); color: #fff; flex: 1; }
        .btn-warning { background: var(--purple); color: #fff; flex: 1; }
        .btn-group { display: flex; gap: 10px; margin-top: 12px; }
        .asset-info { background: var(--surface); border-radius: 10px; padding: 12px; border: 1px solid var(--border); }
        .row { display: flex; justify-content: space-between; gap: 12px; padding: 7px 0; border-bottom: 1px solid #1e293b; font-size: 13.5px; }
        .row:last-child { border-bottom: none; }
        .row .k { color: var(--muted); flex-shrink: 0; }
        .row .v { font-weight: 600; color: #f1f5f9; text-align: right; word-break: break-all; }
        .row .v.accent { color: #60a5fa; }
        .empty-warn { color: #fca5a5; padding: 8px 2px; font-size: 13.5px; line-height: 1.5; }
        .toast { position: fixed; bottom: 20px; left: 50%; transform: translateX(-50%); background: #1e293b; color: #fff; padding: 10px 18px; border-radius: 999px; border: 1px solid var(--border); font-size: 13.5px; box-shadow: 0 10px 25px rgba(0,0,0,0.5); opacity: 0; pointer-events: none; transition: 0.25s; z-index: 1000; max-width: 90vw; text-align: center; }
        .toast.show { opacity: 1; }
        #videoContainer { display: none; margin-bottom: 12px; border-radius: 10px; overflow: hidden; background: #000; position: relative; border: 1px solid var(--border); }
        #cameraVideo { width: 100%; height: 220px; object-fit: cover; display: block; }
        .close-camera { position: absolute; top: 8px; right: 8px; background: rgba(15,23,42,0.8); color: #fff; border: 1px solid var(--border); border-radius: 50%; width: 32px; height: 32px; cursor: pointer; }
        .auth-card { border-color: rgba(245,158,11,0.45); background: rgba(245,158,11,0.08); }
      </style>
    </head>
    <body>
      <div class="header">
        <div>
          <div class="title">IT 资产移动盘点</div>
          <div class="subtitle">局域网实时核验 · 扫码穿透解析</div>
        </div>
        <div class="badge" id="onlineBadge">联机就绪</div>
      </div>

      <div class="card auth-card" id="authCard" style="display:none;">
        <label>访问令牌鉴权（请联系 IT 管理员获取 AgentToken）：</label>
        <div class="scan-box">
          <input type="password" id="tokenInput" class="scan-input" placeholder="输入盘点访问令牌">
          <button class="btn btn-camera" id="btnSaveToken">保存令牌</button>
        </div>
      </div>

      <div class="card">
        <label>选择进行中的盘点任务</label>
        <select id="taskSelect"><option value="">正在加载盘点任务...</option></select>

        <label>盘点操作员姓名</label>
        <input type="text" id="operatorName" value="IT运维员" placeholder="请输入盘点人姓名">

        <label>资产编号 / 序列号 / 二维码扫描</label>
        <div class="scan-box">
          <input type="text" id="swInput" class="scan-input" placeholder="扫描二维码或输入资产编号" autofocus>
          <button class="btn btn-camera" id="btnCamera">相机扫码</button>
        </div>

        <div id="videoContainer">
          <button class="close-camera" id="btnCloseCamera" aria-label="关闭摄像头">×</button>
          <video id="cameraVideo" playsinline></video>
        </div>

        <button class="btn btn-primary" id="btnQuery">检索资产</button>
      </div>

      <div class="card" id="cardResult" style="display:none;">
        <label style="color:#60a5fa;">资产比对与现场核实</label>
        <div class="asset-info" id="assetDetails"></div>

        <div style="margin-top:12px;">
          <label>现场实际责任人（无变更请保持原值）</label>
          <input type="text" id="actualUser" placeholder="保持原责任人或输入新责任人">
          <label>现场实际使用部门</label>
          <input type="text" id="actualDept" placeholder="保持原部门或输入新部门">
        </div>

        <div class="btn-group">
          <button class="btn btn-success" id="btnConfirmNormal">确认已盘</button>
          <button class="btn btn-warning" id="btnConfirmProfit">登记盘盈</button>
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
        const authCard = document.getElementById('authCard');
        const tokenInput = document.getElementById('tokenInput');
        const btnSaveToken = document.getElementById('btnSaveToken');
        const onlineBadge = document.getElementById('onlineBadge');

        let currentAsset = null;
        let mediaStream = null;
        let scanInterval = null;
        let submitting = false;

        // 从 URL 捕获一次性令牌后立刻写入 sessionStorage 并从地址栏抹除，防历史/Referer 泄露
        const params = new URLSearchParams(window.location.search);
        const queryToken = params.get('token');
        const initialSwNo = params.get('swNo') || '';
        if (queryToken) {
          sessionStorage.setItem('itasset_mobile_token', queryToken);
          params.delete('token');
          const qs = params.toString();
          window.history.replaceState({}, '', window.location.pathname + (qs ? '?' + qs : ''));
        }

        function getToken() {
          return sessionStorage.getItem('itasset_mobile_token') || '';
        }

        function authHeaders(extra = {}) {
          const t = getToken();
          return t ? { ...extra, 'X-Agent-Token': t } : extra;
        }

        function showToast(msg) {
          toastEl.textContent = msg;
          toastEl.classList.add('show');
          if (navigator.vibrate) navigator.vibrate(80);
          setTimeout(() => toastEl.classList.remove('show'), 2600);
        }

        // 与后端 InventoryScanParser 对齐的二维码载荷穿透解析
        function parseScannedPayload(raw) {
          if (!raw) return '';
          const clean = raw.trim();
          const mUrl = clean.match(/(?:\/m\/asset\/|\/mobile\/inventory\?[^#\s]*\bswNo=)([A-Za-z0-9_\-\.%]+)/i);
          if (mUrl && mUrl[1]) {
            try { return decodeURIComponent(mUrl[1]).trim(); } catch { return mUrl[1].trim(); }
          }
          const mLabel = clean.match(/资产编号[：:]\s*([A-Za-z0-9_\-\.]+)/);
          if (mLabel && mLabel[1]) return mLabel[1].trim();
          return clean.split(/\r?\n/)[0].trim();
        }

        function appendDetailRow(container, label, value, isAccent) {
          const row = document.createElement('div');
          row.className = 'row';
          const k = document.createElement('span');
          k.className = 'k';
          k.textContent = label;
          const v = document.createElement('span');
          v.className = isAccent ? 'v accent' : 'v';
          v.textContent = value;
          row.appendChild(k);
          row.appendChild(v);
          container.appendChild(row);
        }

        async function loadTasks() {
          try {
            const res = await fetch('/api/inventory/tasks', { headers: authHeaders() });
            if (res.status === 401) {
              authCard.style.display = 'block';
              onlineBadge.textContent = '需要令牌';
              onlineBadge.classList.add('warn');
              taskSelect.textContent = '';
              const opt = document.createElement('option');
              opt.value = '';
              opt.textContent = '请先输入访问令牌完成鉴权';
              taskSelect.appendChild(opt);
              return;
            }
            authCard.style.display = 'none';
            onlineBadge.textContent = '联机就绪';
            onlineBadge.classList.remove('warn');

            const data = await res.json();
            const prevSelected = taskSelect.value;
            taskSelect.textContent = '';
            if (!Array.isArray(data) || data.length === 0) {
              const opt = document.createElement('option');
              opt.value = '';
              opt.textContent = '暂无进行中的盘点任务';
              taskSelect.appendChild(opt);
              return;
            }
            data.forEach(t => {
              const opt = document.createElement('option');
              opt.value = String(t.taskId);
              const extra = t.surplusAssets > 0 ? ` + 盘盈${t.surplusAssets}` : '';
              opt.textContent = `${t.taskName} (${t.checkedAssets}/${t.totalAssets}已盘${extra}) [${t.status}]`;
              taskSelect.appendChild(opt);
            });
            if (prevSelected && Array.from(taskSelect.options).some(o => o.value === prevSelected)) {
              taskSelect.value = prevSelected;
            }
          } catch (e) {
            taskSelect.textContent = '';
            const opt = document.createElement('option');
            opt.value = '';
            opt.textContent = '加载失败，请检查局域网服务连接';
            taskSelect.appendChild(opt);
          }
        }

        async function queryAsset(rawVal) {
          const sw = parseScannedPayload(rawVal);
          if (!sw) return showToast('请输入或扫描资产编号');
          swInput.value = sw;
          try {
            const res = await fetch('/api/inventory/asset/' + encodeURIComponent(sw), { headers: authHeaders() });
            if (res.status === 401) {
              authCard.style.display = 'block';
              return showToast('令牌未授权，请先保存有效令牌');
            }
            assetDetails.textContent = '';
            if (!res.ok) {
              currentAsset = { swNo: sw, ownerName: '', department: '' };
              const warn = document.createElement('div');
              warn.className = 'empty-warn';
              warn.textContent = `未在主台账中查询到 [${sw}]，可直接登记为本次任务盘盈资产。`;
              assetDetails.appendChild(warn);
              actualUser.value = '';
              actualDept.value = '';
              cardResult.style.display = 'block';
              return;
            }
            const a = await res.json();
            currentAsset = a;
            appendDetailRow(assetDetails, '资产编号', a.swNo || sw, true);
            appendDetailRow(assetDetails, '设备型号', `${a.brand || ''} ${a.model || ''}`.trim() || '-', false);
            appendDetailRow(assetDetails, '原厂序列号', a.hostSN || '-', false);
            appendDetailRow(assetDetails, '当前责任人', a.ownerName || '闲置 / 未分配', false);
            appendDetailRow(assetDetails, '使用部门', a.department || '-', false);
            appendDetailRow(assetDetails, '存放厂区', `${a.site || ''} ${a.floor || ''}`.trim() || '-', false);
            appendDetailRow(assetDetails, '资产状态', a.status || '-', false);
            const nbv = typeof a.netBookValue === 'number' ? a.netBookValue.toFixed(2) : '0.00';
            appendDetailRow(assetDetails, '账面净值', `¥ ${nbv}`, false);

            actualUser.value = a.ownerName || '';
            actualDept.value = a.department || '';
            cardResult.style.display = 'block';
            cardResult.scrollIntoView({ behavior: 'smooth' });
          } catch (e) {
            showToast('检索异常：' + e.message);
          }
        }

        async function submitScan(isProfit) {
          if (submitting) return;
          const taskId = parseInt(taskSelect.value, 10);
          if (!taskId) return showToast('请先选择有效盘点任务');
          if (!currentAsset || !currentAsset.swNo) return showToast('无待盘点资产');

          submitting = true;
          btnConfirmNormal.disabled = true;
          btnConfirmProfit.disabled = true;
          try {
            const payload = {
              taskId,
              swNo: currentAsset.swNo,
              operatorName: document.getElementById('operatorName').value.trim() || 'Mobile',
              isProfit,
              newOwner: actualUser.value.trim(),
              newDept: actualDept.value.trim()
            };
            const res = await fetch('/api/inventory/scan', {
              method: 'POST',
              headers: authHeaders({ 'Content-Type': 'application/json' }),
              body: JSON.stringify(payload)
            });
            const data = await res.json();
            if (res.ok) {
              showToast(data.message || '盘点提交成功');
              cardResult.style.display = 'none';
              swInput.value = '';
              swInput.focus();
              loadTasks();
            } else {
              showToast(data.error || '提交失败');
            }
          } catch (e) {
            showToast('网络提交异常：' + e.message);
          } finally {
            submitting = false;
            btnConfirmNormal.disabled = false;
            btnConfirmProfit.disabled = false;
          }
        }

        btnSaveToken.onclick = () => {
          const val = tokenInput.value.trim();
          if (!val) return showToast('请输入访问令牌');
          sessionStorage.setItem('itasset_mobile_token', val);
          tokenInput.value = '';
          loadTasks();
        };

        btnQuery.onclick = () => queryAsset(swInput.value);
        swInput.onkeydown = (e) => { if (e.key === 'Enter') queryAsset(swInput.value); };
        btnConfirmNormal.onclick = () => submitScan(false);
        btnConfirmProfit.onclick = () => submitScan(true);

        function stopCamera() {
          if (scanInterval !== null) {
            clearInterval(scanInterval);
            scanInterval = null;
          }
          if (mediaStream) {
            mediaStream.getTracks().forEach(t => t.stop());
            mediaStream = null;
          }
          cameraVideo.srcObject = null;
          videoContainer.style.display = 'none';
        }

        btnCamera.onclick = async () => {
          stopCamera();
          if (!navigator.mediaDevices || !navigator.mediaDevices.getUserMedia) {
            return showToast('当前非 HTTPS 安全上下文，请使用扫码枪输入或配置 HTTPS 反向代理');
          }
          videoContainer.style.display = 'block';
          try {
            mediaStream = await navigator.mediaDevices.getUserMedia({ video: { facingMode: 'environment' } });
            cameraVideo.srcObject = mediaStream;
            await cameraVideo.play();
            if ('BarcodeDetector' in window) {
              const detector = new BarcodeDetector({ formats: ['code_128', 'qr_code', 'ean_13'] });
              scanInterval = setInterval(async () => {
                if (videoContainer.style.display === 'none') { stopCamera(); return; }
                try {
                  const codes = await detector.detect(cameraVideo);
                  if (codes.length > 0 && codes[0].rawValue) {
                    const raw = codes[0].rawValue;
                    stopCamera();
                    queryAsset(raw);
                  }
                } catch {}
              }, 380);
            } else {
              showToast('当前浏览器不支持原生 BarcodeDetector，请手动或蓝牙扫码枪录入');
            }
          } catch (e) {
            showToast('打开摄像头失败：' + e.message);
            stopCamera();
          }
        };

        btnCloseCamera.onclick = stopCamera;
        window.addEventListener('pagehide', stopCamera);
        window.addEventListener('beforeunload', stopCamera);

        loadTasks().then(() => {
          if (initialSwNo) queryAsset(initialSwNo);
        });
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
