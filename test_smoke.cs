using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ITAssetManager;
using ITAssetManager.Services;

class SmokeTest {
    static async Task Main() {
        Console.WriteLine("================ 自动化回归测试 ================");

        // 1. 验证日期规整函数 NormalizeDate
        Console.WriteLine("\n[1] 验证 BuyDate 日期归一化...");
        AssertEqual("2026-08-31", Asset.NormalizeDate("2026-08-31"));
        AssertEqual("2026-08-31", Asset.NormalizeDate("2026/8/31"));
        AssertEqual("2026-08-31", Asset.NormalizeDate("2026.8.31"));
        AssertEqual("2026-08-31", Asset.NormalizeDate("20260831"));
        AssertEqual("2026-08-31", Asset.NormalizeDate("2026-8-31"));
        AssertEqual(null, Asset.NormalizeDate(""));
        AssertEqual(null, Asset.NormalizeDate("   "));
        AssertEqual(null, Asset.NormalizeDate(null));
        Console.WriteLine(" -> NormalizeDate 测试全部 PASS!");

        // 2. 验证 CurrentUser EnsureAdmin 权限强校验
        Console.WriteLine("\n[2] 验证 CurrentUser.EnsureAdmin 权限防御...");
        CurrentUser.Role = "User";
        bool caught = false;
        try {
            CurrentUser.EnsureAdmin("彻底删除资产");
        } catch (UnauthorizedAccessException ex) {
            caught = true;
            Console.WriteLine(" -> 非管理员成功拦截: " + ex.Message);
        }
        if (!caught) throw new Exception("权限拦截失效！");

        CurrentUser.Role = "Admin";
        CurrentUser.EnsureAdmin("彻底删除资产");
        Console.WriteLine(" -> 管理员通过校验 PASS!");

        // 3. 验证 AssetDiscoveryService 快速 TCP 端口预检短路
        Console.WriteLine("\n[3] 验证 AssetDiscoveryService 135 端口短路逻辑...");
        var invalidHostResult = await AssetDiscoveryService.TestConnectionWithTimeoutAsync("192.0.2.1", new DiscoveryCredentials());
        Console.WriteLine($" -> 无效主机测试结果: Success={invalidHostResult.Success}, ErrorMsg={invalidHostResult.ErrorMessage}");
        if (invalidHostResult.Success) throw new Exception("无效主机应返回失败！");

        Console.WriteLine("\n================ 全部核心回归测试 PASS! ================");
    }

    static void AssertEqual(string? expected, string? actual) {
        if (expected != actual) {
            throw new Exception($"断言失败: Expected [{expected}], Actual [{actual}]");
        }
    }
}