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

WebApplication app = builder.Build();

// 启动即幂等补齐数据库结构（老库自动补 Agent_Reports 表与 Agent_LastSeen 列，不动已有数据）
if (!DatabaseInitializer.EnsureDatabase())
{
    app.Logger.LogError("数据库初始化失败：请检查程序目录下 DbConnStr.local.txt 连接串是否正确。");
}

// 共享令牌：Agent 与部署脚本内置同一令牌（内网场景）；留空则不校验（仅限隔离测试环境）
string expectedToken = builder.Configuration["AgentToken"] ?? string.Empty;

// 连通性探测：Agent 上报前/部署排错用
app.MapGet("/api/health", () => Results.Ok(new
{
    status = "ok",
    service = "ITAssetManager.Server",
    time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
}));

// Agent 采集上报入口：令牌校验 → 落暂存表 → 已知资产自动刷新
app.MapPost("/api/agent/report", async (HttpRequest request, AgentReportService service) =>
{
    if (!string.IsNullOrEmpty(expectedToken))
    {
        string token = request.Headers["X-Agent-Token"].ToString();
        if (!string.Equals(token, expectedToken, StringComparison.Ordinal))
        {
            return Results.Json(new { error = "令牌无效" }, statusCode: 401);
        }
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

app.Logger.LogInformation("Agent 上报接收服务已启动，监听端口 {Port}", port);
app.Run();
