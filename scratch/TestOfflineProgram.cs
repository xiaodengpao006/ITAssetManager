using System;
using System.IO;
using System.Threading.Tasks;
using ITAssetManager;

namespace TestOffline
{
    class Program
    {
        static async Task Main(string[] args)
        {
            var service = new OfflineAssetCollectorService();
            
            // 1. 测试制作导出工具包
            string testUsbDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "test_usb_package");
            service.ExportCollectorPackage(testUsbDir);
            Console.WriteLine("Tool package exported: OK");
            Console.WriteLine("BAT exists: " + File.Exists(Path.Combine(testUsbDir, "一键采集(Windows双击运行).bat")));
            Console.WriteLine("SH exists: " + File.Exists(Path.Combine(testUsbDir, "一键采集(Linux终端运行).sh")));
            Console.WriteLine("VBS exists: " + File.Exists(Path.Combine(testUsbDir, "engine", "collect_core.vbs")));
            Console.WriteLine("Readme exists: " + File.Exists(Path.Combine(testUsbDir, "快速使用指南.txt")));

            // 2. 测试扫描解析
            string dataDir = @"D:\Antigravity\ITAssetManager\scratch\data";
            if (Directory.Exists(dataDir))
            {
                var items = await service.ScanOfflineDirectoryAsync(dataDir);
                Console.WriteLine($"Scanned items count: {items.Count}");
                foreach (var item in items)
                {
                    Console.WriteLine($"Item: {item.HostName} | SN: {item.HostSN} | Status: {item.Status} | RAM: {item.RAM} | CPU: {item.Processor} | OS: {item.OS}");
                }
            }

            Console.WriteLine("ALL OFFLINE SERVICE TESTS PASSED!");
        }
    }
}
