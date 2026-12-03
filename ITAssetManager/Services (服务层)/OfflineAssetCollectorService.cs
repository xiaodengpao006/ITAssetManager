using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace ITAssetManager
{
    /// <summary>
    /// 离线采集条目模型（供 U 盘绿色采集包、工作台表格与合流对账复用）
    /// </summary>
    public class OfflineCollectItem
    {
        public bool IsSelected { get; set; } = true;
        public string Status { get; set; } = "待处理";
        public string StatusColor { get; set; } = "#10B981"; // 绿色
        public string StatusBg { get; set; } = "#1810B981";

        public string SwNo { get; set; } = string.Empty;
        public string HostName { get; set; } = string.Empty;
        public string HostSN { get; set; } = string.Empty;
        public string Brand { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public string DeviceType { get; set; } = "台式机/工控机";
        public string OS { get; set; } = string.Empty;
        public string OSVersion { get; set; } = string.Empty;
        public string Processor { get; set; } = string.Empty;
        public string RAM { get; set; } = string.Empty;
        public string MemoryDetail { get; set; } = string.Empty;
        public string HardDisk { get; set; } = string.Empty;
        public string DiskSerials { get; set; } = string.Empty;
        public string IPAddress { get; set; } = string.Empty;
        public string MacAddress { get; set; } = string.Empty;
        public string VideoController { get; set; } = string.Empty;
        public string BatteryHealth { get; set; } = string.Empty;
        public string LastBootTime { get; set; } = string.Empty;
        public string OwnerName { get; set; } = string.Empty;
        public string Department { get; set; } = "生产车间";
        public string NetworkMode { get; set; } = "生产网隔离";
        public string CollectorVersion { get; set; } = "3.0-Universal";
        public string CollectorPlatform { get; set; } = "Windows";
        public string CollectedAt { get; set; } = string.Empty;
        public string FilePath { get; set; } = string.Empty;

        // 对账与审计标志
        public bool IsExistingInLedger { get; set; }
        public bool IsHardwareDrift { get; set; }
        public bool IsUnauthorizedDowngrade { get; set; }
        public string DriftDetails { get; set; } = string.Empty;
        public string ExistingLedgerDetail { get; set; } = string.Empty;
    }

    /// <summary>
    /// 生产网与物理隔离设备绿色免安装巡检采集服务 (全球 IT 经理级离线资产治理架构)
    /// 功能：
    /// 1. 生成 U 盘随插即用全兼容绿色采集包（零安装、零依赖、全面支持 Windows XP/7/8/10/11/Linux/工控平板 32/64位）
    /// 2. 批量扫描并深度解析离线采集 JSON 数据包，智能对账比对存量台账，识别硬件配置漂移与私拆减配盗窃
    /// 3. 批量合流增量入库并完成现场实物打卡核验
    /// </summary>
    public class OfflineAssetCollectorService
    {
        private readonly AssetRepository _assetRepository;

        public OfflineAssetCollectorService(AssetRepository? assetRepository = null)
        {
            _assetRepository = assetRepository ?? new AssetRepository();
        }

        #region 1. 采集脚本与绿色工具包生成 (全兼容 Windows & Linux)

        /// <summary>
        /// 生成 Windows 零依赖原生 VBScript 采集核心 (兼容 WinXP/Win7/Win8/Win10/Win11/工控平板 32/64位)
        /// 采用 ADODB.Stream 写入标准 UTF-8 编码 JSON，根除老旧系统代码页乱码问题
        /// </summary>
        public string GenerateCoreVbsScript()
        {
            var sb = new StringBuilder();
            sb.AppendLine("' ==============================================================================");
            sb.AppendLine("' 企业 IT 资产离线采集核心引擎 (零依赖纯原生 VBScript，兼容 XP / 7 / 8 / 10 / 11 / 工控平板)");
            sb.AppendLine("' ==============================================================================");
            sb.AppendLine("On Error Resume Next");
            sb.AppendLine();
            sb.AppendLine("Dim objWMIService, objNetwork, objFSO");
            sb.AppendLine("Dim hostName, userName, osName, osVersion, osArch, installDate, lastBootTime");
            sb.AppendLine("Dim colOS, objOS, colProcArch, objProcArch");
            sb.AppendLine("Dim colCS, objCS, brand, model, totalRamBytes");
            sb.AppendLine("Dim colBIOS, objBIOS, hostSN, biosVersion");
            sb.AppendLine("Dim colCPU, objCPU, cpuName, cpuCores, cpuLogical");
            sb.AppendLine("Dim colMem, objMem, ramTotalBytes, ramSlotsCount, ramDetails, capBytes, capGB");
            sb.AppendLine("Dim colDisks, objDisk, diskSummary, diskSerials, dModel, dSizeGB, dSerial");
            sb.AppendLine("Dim colNIC, objNIC, ipList, macList, arrIP, i, ipVal");
            sb.AppendLine("Dim colGPU, objGPU, gpuList, gName");
            sb.AppendLine("Dim colBattery, objBattery, hasBattery, batteryHealth");
            sb.AppendLine("Dim devType, finalRamGB, ramStr, json");
            sb.AppendLine("Dim scriptDir, outDir, cleanSN, outFileName, outFilePath, objStream");
            sb.AppendLine();
            sb.AppendLine("Set objNetwork = CreateObject(\"WScript.Network\")");
            sb.AppendLine("Set objFSO = CreateObject(\"Scripting.FileSystemObject\")");
            sb.AppendLine("Set objWMIService = GetObject(\"winmgmts:{impersonationLevel=impersonate}!\\\\.\\root\\cimv2\")");
            sb.AppendLine();
            sb.AppendLine("If Err.Number <> 0 Then");
            sb.AppendLine("    WScript.Echo \"ERROR: 无法连接 WMI 服务 (错误代码: \" & Hex(Err.Number) & \")\"");
            sb.AppendLine("    WScript.Quit 1");
            sb.AppendLine("End If");
            sb.AppendLine();
            sb.AppendLine("' 1. 主机名与系统基本信息");
            sb.AppendLine("hostName = objNetwork.ComputerName");
            sb.AppendLine("userName = objNetwork.UserName");
            sb.AppendLine();
            sb.AppendLine("Set colOS = objWMIService.ExecQuery(\"Select Caption, Version, OSArchitecture, InstallDate, LastBootUpTime From Win32_OperatingSystem\")");
            sb.AppendLine("For Each objOS in colOS");
            sb.AppendLine("    osName = Trim(objOS.Caption)");
            sb.AppendLine("    osVersion = Trim(objOS.Version)");
            sb.AppendLine("    osArch = Trim(objOS.OSArchitecture)");
            sb.AppendLine("    lastBootTime = FormatWmiDate(objOS.LastBootUpTime)");
            sb.AppendLine("    installDate = FormatWmiDate(objOS.InstallDate)");
            sb.AppendLine("Next");
            sb.AppendLine();
            sb.AppendLine("' XP/2003 降级兼容：Win32_OperatingSystem 无 OSArchitecture 属性");
            sb.AppendLine("If osArch = \"\" Then");
            sb.AppendLine("    Set colProcArch = objWMIService.ExecQuery(\"Select AddressWidth From Win32_Processor\")");
            sb.AppendLine("    For Each objProcArch in colProcArch");
            sb.AppendLine("        If objProcArch.AddressWidth = 64 Then");
            sb.AppendLine("            osArch = \"64-bit\"");
            sb.AppendLine("        Else");
            sb.AppendLine("            osArch = \"32-bit\"");
            sb.AppendLine("        End If");
            sb.AppendLine("        Exit For");
            sb.AppendLine("    Next");
            sb.AppendLine("End If");
            sb.AppendLine();
            sb.AppendLine("' 2. 品牌与电脑型号");
            sb.AppendLine("totalRamBytes = 0");
            sb.AppendLine("Set colCS = objWMIService.ExecQuery(\"Select Manufacturer, Model, TotalPhysicalMemory From Win32_ComputerSystem\")");
            sb.AppendLine("For Each objCS in colCS");
            sb.AppendLine("    brand = Trim(objCS.Manufacturer)");
            sb.AppendLine("    model = Trim(objCS.Model)");
            sb.AppendLine("    totalRamBytes = CDbl(objCS.TotalPhysicalMemory)");
            sb.AppendLine("Next");
            sb.AppendLine();
            sb.AppendLine("' 3. 主板 BIOS 序列号");
            sb.AppendLine("hostSN = \"\"");
            sb.AppendLine("Set colBIOS = objWMIService.ExecQuery(\"Select SerialNumber, SMBIOSBIOSVersion, ReleaseDate From Win32_BIOS\")");
            sb.AppendLine("For Each objBIOS in colBIOS");
            sb.AppendLine("    hostSN = Trim(objBIOS.SerialNumber)");
            sb.AppendLine("    biosVersion = Trim(objBIOS.SMBIOSBIOSVersion)");
            sb.AppendLine("Next");
            sb.AppendLine();
            sb.AppendLine("If hostSN = \"\" Or InStr(LCase(hostSN), \"o.e.m\") > 0 Or InStr(LCase(hostSN), \"default\") > 0 Or InStr(LCase(hostSN), \"none\") > 0 Or hostSN = \"0123456789\" Then");
            sb.AppendLine("    hostSN = \"UNKNOWN-SN\"");
            sb.AppendLine("End If");
            sb.AppendLine();
            sb.AppendLine("' 4. CPU 处理器");
            sb.AppendLine("cpuName = \"\"");
            sb.AppendLine("Set colCPU = objWMIService.ExecQuery(\"Select Name, NumberOfCores, NumberOfLogicalProcessors From Win32_Processor\")");
            sb.AppendLine("For Each objCPU in colCPU");
            sb.AppendLine("    cpuName = Trim(objCPU.Name)");
            sb.AppendLine("    cpuCores = objCPU.NumberOfCores");
            sb.AppendLine("    cpuLogical = objCPU.NumberOfLogicalProcessors");
            sb.AppendLine("    Exit For");
            sb.AppendLine("Next");
            sb.AppendLine();
            sb.AppendLine("' 5. 内存大小与插槽明细");
            sb.AppendLine("ramTotalBytes = 0");
            sb.AppendLine("ramSlotsCount = 0");
            sb.AppendLine("ramDetails = \"\"");
            sb.AppendLine("Set colMem = objWMIService.ExecQuery(\"Select Capacity, Speed, DeviceLocator From Win32_PhysicalMemory\")");
            sb.AppendLine("For Each objMem in colMem");
            sb.AppendLine("    capBytes = CDbl(objMem.Capacity)");
            sb.AppendLine("    ramTotalBytes = ramTotalBytes + capBytes");
            sb.AppendLine("    ramSlotsCount = ramSlotsCount + 1");
            sb.AppendLine("    capGB = Round(capBytes / 1073741824, 1)");
            sb.AppendLine("    If ramDetails <> \"\" Then ramDetails = ramDetails & \"; \"");
            sb.AppendLine("    ramDetails = ramDetails & Trim(objMem.DeviceLocator) & \": \" & capGB & \"GB\"");
            sb.AppendLine("    If objMem.Speed > 0 Then ramDetails = ramDetails & \" @\" & objMem.Speed & \"MHz\"");
            sb.AppendLine("Next");
            sb.AppendLine();
            sb.AppendLine("If ramTotalBytes > 0 Then");
            sb.AppendLine("    finalRamGB = Round(ramTotalBytes / 1073741824, 1)");
            sb.AppendLine("ElseIf totalRamBytes > 0 Then");
            sb.AppendLine("    finalRamGB = Round(totalRamBytes / 1073741824, 1)");
            sb.AppendLine("Else");
            sb.AppendLine("    finalRamGB = 0");
            sb.AppendLine("End If");
            sb.AppendLine("ramStr = CStr(finalRamGB) & \" GB\"");
            sb.AppendLine();
            sb.AppendLine("' 6. 硬盘信息 (型号 + 容量 + 序列号；过滤 USB 移动盘)");
            sb.AppendLine("diskSummary = \"\"");
            sb.AppendLine("diskSerials = \"\"");
            sb.AppendLine("Set colDisks = objWMIService.ExecQuery(\"Select Model, Size, SerialNumber, InterfaceType From Win32_DiskDrive\")");
            sb.AppendLine("For Each objDisk in colDisks");
            sb.AppendLine("    If InStr(UCase(objDisk.InterfaceType), \"USB\") = 0 Then");
            sb.AppendLine("        dModel = Trim(objDisk.Model)");
            sb.AppendLine("        dSizeGB = Round(CDbl(objDisk.Size) / 1073741824, 0)");
            sb.AppendLine("        dSerial = Trim(objDisk.SerialNumber)");
            sb.AppendLine("        If dModel <> \"\" Then");
            sb.AppendLine("            If diskSummary <> \"\" Then diskSummary = diskSummary & \"; \"");
            sb.AppendLine("            diskSummary = diskSummary & dModel & \" (\" & dSizeGB & \"GB)\"");
            sb.AppendLine("            If dSerial <> \"\" Then");
            sb.AppendLine("                If diskSerials <> \"\" Then diskSerials = diskSerials & \"; \"");
            sb.AppendLine("                diskSerials = diskSerials & dSerial");
            sb.AppendLine("            End If");
            sb.AppendLine("        End If");
            sb.AppendLine("    End If");
            sb.AppendLine("Next");
            sb.AppendLine();
            sb.AppendLine("' 7. 网络适配器 (IP 与 MAC)");
            sb.AppendLine("ipList = \"\"");
            sb.AppendLine("macList = \"\"");
            sb.AppendLine("Set colNIC = objWMIService.ExecQuery(\"Select IPAddress, MACAddress, IPEnabled From Win32_NetworkAdapterConfiguration Where IPEnabled=True\")");
            sb.AppendLine("For Each objNIC in colNIC");
            sb.AppendLine("    If Not IsNull(objNIC.IPAddress) Then");
            sb.AppendLine("        arrIP = objNIC.IPAddress");
            sb.AppendLine("        For i = 0 To UBound(arrIP)");
            sb.AppendLine("            ipVal = arrIP(i)");
            sb.AppendLine("            If InStr(ipVal, \".\") > 0 And ipVal <> \"127.0.0.1\" And Left(ipVal, 7) <> \"169.254\" Then");
            sb.AppendLine("                If ipList <> \"\" Then ipList = ipList & \"; \"");
            sb.AppendLine("                ipList = ipList & ipVal");
            sb.AppendLine("            End If");
            sb.AppendLine("        Next");
            sb.AppendLine("    End If");
            sb.AppendLine("    If Not IsNull(objNIC.MACAddress) And Trim(objNIC.MACAddress) <> \"\" Then");
            sb.AppendLine("        If macList <> \"\" Then macList = macList & \"; \"");
            sb.AppendLine("        macList = macList & Trim(objNIC.MACAddress)");
            sb.AppendLine("    End If");
            sb.AppendLine("Next");
            sb.AppendLine();
            sb.AppendLine("' 8. 显卡");
            sb.AppendLine("gpuList = \"\"");
            sb.AppendLine("Set colGPU = objWMIService.ExecQuery(\"Select Name From Win32_VideoController\")");
            sb.AppendLine("For Each objGPU in colGPU");
            sb.AppendLine("    gName = Trim(objGPU.Name)");
            sb.AppendLine("    If gName <> \"\" Then");
            sb.AppendLine("        If gpuList <> \"\" Then gpuList = gpuList & \"; \"");
            sb.AppendLine("        gpuList = gpuList & gName");
            sb.AppendLine("    End If");
            sb.AppendLine("Next");
            sb.AppendLine();
            sb.AppendLine("' 9. 电池与设备类型判定");
            sb.AppendLine("hasBattery = False");
            sb.AppendLine("batteryHealth = \"\"");
            sb.AppendLine("Set colBattery = objWMIService.ExecQuery(\"Select EstimatedChargeRemaining, BatteryStatus From Win32_Battery\")");
            sb.AppendLine("For Each objBattery in colBattery");
            sb.AppendLine("    hasBattery = True");
            sb.AppendLine("    batteryHealth = \"电量: \" & objBattery.EstimatedChargeRemaining & \"%\"");
            sb.AppendLine("Next");
            sb.AppendLine();
            sb.AppendLine("devType = \"台式机/工控机\"");
            sb.AppendLine("If hasBattery Then");
            sb.AppendLine("    If InStr(LCase(model), \"pad\") > 0 Or InStr(LCase(model), \"tablet\") > 0 Or InStr(LCase(model), \"surface\") > 0 Then");
            sb.AppendLine("        devType = \"工控平板\"");
            sb.AppendLine("    Else");
            sb.AppendLine("        devType = \"笔记本\"");
            sb.AppendLine("    End If");
            sb.AppendLine("ElseIf InStr(LCase(model), \"server\") > 0 Or InStr(LCase(osName), \"server\") > 0 Then");
            sb.AppendLine("    devType = \"服务器\"");
            sb.AppendLine("End If");
            sb.AppendLine();
            sb.AppendLine("' 10. 组装 JSON");
            sb.AppendLine("json = \"{\" & vbCrLf");
            sb.AppendLine("json = json & \"  \"\"CollectorVersion\"\": \"\"3.0-UniversalVBS\"\",\" & vbCrLf");
            sb.AppendLine("json = json & \"  \"\"CollectorPlatform\"\": \"\"Windows (VBScript/WMI)\"\",\" & vbCrLf");
            sb.AppendLine("json = json & \"  \"\"CollectedAt\"\": \"\"\" & Now() & \"\"\",\" & vbCrLf");
            sb.AppendLine("json = json & \"  \"\"HostName\"\": \"\"\" & EscapeJson(hostName) & \"\"\",\" & vbCrLf");
            sb.AppendLine("json = json & \"  \"\"HostSN\"\": \"\"\" & EscapeJson(hostSN) & \"\"\",\" & vbCrLf");
            sb.AppendLine("json = json & \"  \"\"Brand\"\": \"\"\" & EscapeJson(brand) & \"\"\",\" & vbCrLf");
            sb.AppendLine("json = json & \"  \"\"Model\"\": \"\"\" & EscapeJson(model) & \"\"\",\" & vbCrLf");
            sb.AppendLine("json = json & \"  \"\"DeviceType\"\": \"\"\" & EscapeJson(devType) & \"\"\",\" & vbCrLf");
            sb.AppendLine("json = json & \"  \"\"OS\"\": \"\"\" & EscapeJson(osName) & \" \" & EscapeJson(osArch) & \"\"\",\" & vbCrLf");
            sb.AppendLine("json = json & \"  \"\"OSVersion\"\": \"\"\" & EscapeJson(osVersion) & \"\"\",\" & vbCrLf");
            sb.AppendLine("json = json & \"  \"\"Processor\"\": \"\"\" & EscapeJson(cpuName) & \"\"\",\" & vbCrLf");
            sb.AppendLine("json = json & \"  \"\"RAM\"\": \"\"\" & EscapeJson(ramStr) & \"\"\",\" & vbCrLf");
            sb.AppendLine("json = json & \"  \"\"MemoryDetail\"\": \"\"\" & EscapeJson(ramDetails) & \"\"\",\" & vbCrLf");
            sb.AppendLine("json = json & \"  \"\"HardDisk\"\": \"\"\" & EscapeJson(diskSummary) & \"\"\",\" & vbCrLf");
            sb.AppendLine("json = json & \"  \"\"DiskSerials\"\": \"\"\" & EscapeJson(diskSerials) & \"\"\",\" & vbCrLf");
            sb.AppendLine("json = json & \"  \"\"IPAddress\"\": \"\"\" & EscapeJson(ipList) & \"\"\",\" & vbCrLf");
            sb.AppendLine("json = json & \"  \"\"MacAddress\"\": \"\"\" & EscapeJson(macList) & \"\"\",\" & vbCrLf");
            sb.AppendLine("json = json & \"  \"\"VideoController\"\": \"\"\" & EscapeJson(gpuList) & \"\"\",\" & vbCrLf");
            sb.AppendLine("json = json & \"  \"\"BatteryHealth\"\": \"\"\" & EscapeJson(batteryHealth) & \"\"\",\" & vbCrLf");
            sb.AppendLine("json = json & \"  \"\"LastBootTime\"\": \"\"\" & EscapeJson(lastBootTime) & \"\"\",\" & vbCrLf");
            sb.AppendLine("json = json & \"  \"\"OwnerName\"\": \"\"\" & EscapeJson(userName) & \"\"\",\" & vbCrLf");
            sb.AppendLine("json = json & \"  \"\"NetworkMode\"\": \"\"生产网隔离\"\"\" & vbCrLf");
            sb.AppendLine("json = json & \"}\"");
            sb.AppendLine();
            sb.AppendLine("' 保存到输出文件 (与工具包同级的 data 目录)");
            sb.AppendLine("scriptDir = objFSO.GetParentFolderName(WScript.ScriptFullName)");
            sb.AppendLine("Dim packageRoot");
            sb.AppendLine("packageRoot = objFSO.GetParentFolderName(scriptDir)");
            sb.AppendLine("outDir = objFSO.BuildPath(packageRoot, \"data\")");
            sb.AppendLine("If Not objFSO.FolderExists(outDir) Then");
            sb.AppendLine("    objFSO.CreateFolder(outDir)");
            sb.AppendLine("End If");
            sb.AppendLine();
            sb.AppendLine("cleanSN = Replace(hostSN, \"/\", \"_\")");
            sb.AppendLine("cleanSN = Replace(cleanSN, \"\\\", \"_\")");
            sb.AppendLine("cleanSN = Replace(cleanSN, \":\", \"_\")");
            sb.AppendLine("cleanSN = Replace(cleanSN, \"*\", \"_\")");
            sb.AppendLine("cleanSN = Replace(cleanSN, \"?\", \"_\")");
            sb.AppendLine("cleanSN = Replace(cleanSN, Chr(34), \"_\")");
            sb.AppendLine("cleanSN = Replace(cleanSN, \"<\", \"_\")");
            sb.AppendLine("cleanSN = Replace(cleanSN, \">\", \"_\")");
            sb.AppendLine("cleanSN = Replace(cleanSN, \"|\", \"_\")");
            sb.AppendLine("cleanSN = Replace(cleanSN, \" \", \"\")");
            sb.AppendLine();
            sb.AppendLine("outFileName = hostName & \"_\" & cleanSN & \".asset.json\"");
            sb.AppendLine("outFilePath = objFSO.BuildPath(outDir, outFileName)");
            sb.AppendLine();
            sb.AppendLine("' 使用 ADODB.Stream 写入 UTF-8");
            sb.AppendLine("Set objStream = CreateObject(\"ADODB.Stream\")");
            sb.AppendLine("objStream.Type = 2 ' adTypeText");
            sb.AppendLine("objStream.Charset = \"utf-8\"");
            sb.AppendLine("objStream.Open");
            sb.AppendLine("objStream.WriteText json");
            sb.AppendLine("objStream.SaveToFile outFilePath, 2 ' adSaveCreateOverWrite");
            sb.AppendLine("objStream.Close");
            sb.AppendLine();
            sb.AppendLine("WScript.Echo \"SUCCESS: 资产信息已成功采集至: \" & outFilePath");
            sb.AppendLine();
            sb.AppendLine("' ==============================================================================");
            sb.AppendLine("' 辅助函数");
            sb.AppendLine("' ==============================================================================");
            sb.AppendLine("Function EscapeJson(str)");
            sb.AppendLine("    If IsNull(str) Or str = \"\" Then");
            sb.AppendLine("        EscapeJson = \"\"");
            sb.AppendLine("        Exit Function");
            sb.AppendLine("    End If");
            sb.AppendLine("    Dim res");
            sb.AppendLine("    res = Replace(str, \"\\\", \"\\\\\")");
            sb.AppendLine("    res = Replace(res, Chr(34), \"\\\" & Chr(34))");
            sb.AppendLine("    res = Replace(res, vbCrLf, \"\\n\")");
            sb.AppendLine("    res = Replace(res, vbCr, \"\\n\")");
            sb.AppendLine("    res = Replace(res, vbLf, \"\\n\")");
            sb.AppendLine("    res = Replace(res, vbTab, \"\\t\")");
            sb.AppendLine("    EscapeJson = res");
            sb.AppendLine("End Function");
            sb.AppendLine();
            sb.AppendLine("Function FormatWmiDate(wmiDate)");
            sb.AppendLine("    If IsNull(wmiDate) Or Len(wmiDate) < 14 Then");
            sb.AppendLine("        FormatWmiDate = \"\"");
            sb.AppendLine("        Exit Function");
            sb.AppendLine("    End If");
            sb.AppendLine("    FormatWmiDate = Mid(wmiDate, 1, 4) & \"-\" & Mid(wmiDate, 5, 2) & \"-\" & Mid(wmiDate, 7, 2) & \" \" & Mid(wmiDate, 9, 2) & \":\" & Mid(wmiDate, 11, 2) & \":\" & Mid(wmiDate, 13, 2)");
            sb.AppendLine("End Function");
            return sb.ToString();
        }

        /// <summary>
        /// 生成 Windows 双击运行启动批处理文件
        /// </summary>
        public string GenerateWindowsBatchLauncher()
        {
            var sb = new StringBuilder();
            sb.AppendLine("@echo off");
            sb.AppendLine("@title 企业 IT 资产离线巡检绿色采集工具 (U盘通用版)");
            sb.AppendLine("@color 0A");
            sb.AppendLine("chcp 936 >nul");
            sb.AppendLine("cls");
            sb.AppendLine("echo ==============================================================================");
            sb.AppendLine("echo           企业 IT 资产与隔离机台 - 离线合规巡检采集工具 (U盘绿色免安装版)");
            sb.AppendLine("echo           支持系统: Windows XP / Win7 / Win8 / Win10 / Win11 / 工控平板 (32/64位)");
            sb.AppendLine("echo ==============================================================================");
            sb.AppendLine("echo.");
            sb.AppendLine("echo [1/3] 正在准备采集环境...");
            sb.AppendLine();
            sb.AppendLine("set \"ROOTDIR=%~dp0\"");
            sb.AppendLine("set \"DATADIR=%ROOTDIR%data\"");
            sb.AppendLine("if not exist \"%DATADIR%\" mkdir \"%DATADIR%\"");
            sb.AppendLine();
            sb.AppendLine("echo [2/3] 正在探测本地硬件、出厂序列号、硬盘防盗参数与操作系统基线...");
            sb.AppendLine();
            sb.AppendLine("if exist \"%ROOTDIR%engine\\collect_core.vbs\" (");
            sb.AppendLine("    cscript.exe //nologo \"%ROOTDIR%engine\\collect_core.vbs\"");
            sb.AppendLine(") else (");
            sb.AppendLine("    echo [错误] 找不到核心采集引擎 engine\\collect_core.vbs！");
            sb.AppendLine("    pause");
            sb.AppendLine("    exit /b 1");
            sb.AppendLine(")");
            sb.AppendLine();
            sb.AppendLine("echo.");
            sb.AppendLine("echo [3/3] 采集完成！数据已安全写入 U 盘 data 目录。");
            sb.AppendLine("echo.");
            sb.AppendLine("echo ==============================================================================");
            sb.AppendLine("echo 提示: 请拔出 U 盘并插入 IT 资产管理端，在系统中点击【离线采集】一键对账入库！");
            sb.AppendLine("echo ==============================================================================");
            sb.AppendLine("echo.");
            sb.AppendLine("echo 按任意键退出窗口...");
            sb.AppendLine("pause >nul");
            return sb.ToString();
        }

        /// <summary>
        /// 生成 Linux 原生 POSIX Shell 采集脚本 (兼容各类发行版与工控机，零依赖)
        /// </summary>
        public string GenerateLinuxCollectorScript()
        {
            var sb = new StringBuilder();
            sb.AppendLine("#!/bin/sh");
            sb.AppendLine("# ==============================================================================");
            sb.AppendLine("# 企业 IT 资产离线采集核心引擎 (纯原生 POSIX Shell，兼容各类 Linux 发行版与工控测试机)");
            sb.AppendLine("# ==============================================================================");
            sb.AppendLine();
            sb.AppendLine("SCRIPT_DIR=$(CDPATH= cd -- \"$(dirname -- \"$0\")\" && pwd)");
            sb.AppendLine("DATA_DIR=\"$SCRIPT_DIR/data\"");
            sb.AppendLine("mkdir -p \"$DATA_DIR\"");
            sb.AppendLine();
            sb.AppendLine("# 1. 主机名");
            sb.AppendLine("HOST_NAME=$(hostname 2>/dev/null || cat /etc/hostname 2>/dev/null || echo \"UNKNOWN-HOST\")");
            sb.AppendLine("HOST_NAME=$(echo \"$HOST_NAME\" | tr -d '\\r\\n ')");
            sb.AppendLine();
            sb.AppendLine("# 2. BIOS 序列号与品牌型号 (DMI / Sysfs)");
            sb.AppendLine("HOST_SN=\"\"");
            sb.AppendLine("BRAND=\"\"");
            sb.AppendLine("MODEL=\"\"");
            sb.AppendLine("if [ -d \"/sys/class/dmi/id\" ]; then");
            sb.AppendLine("    [ -f \"/sys/class/dmi/id/product_serial\" ] && HOST_SN=$(cat /sys/class/dmi/id/product_serial 2>/dev/null | tr -d '\\r\\n')");
            sb.AppendLine("    [ -f \"/sys/class/dmi/id/sys_vendor\" ] && BRAND=$(cat /sys/class/dmi/id/sys_vendor 2>/dev/null | tr -d '\\r\\n')");
            sb.AppendLine("    [ -f \"/sys/class/dmi/id/product_name\" ] && MODEL=$(cat /sys/class/dmi/id/product_name 2>/dev/null | tr -d '\\r\\n')");
            sb.AppendLine("fi");
            sb.AppendLine();
            sb.AppendLine("# 提权降级回退");
            sb.AppendLine("if [ -z \"$HOST_SN\" ] || [ \"$HOST_SN\" = \"None\" ] || [ \"$HOST_SN\" = \"Default string\" ]; then");
            sb.AppendLine("    if command -v dmidecode >/dev/null 2>&1; then");
            sb.AppendLine("        HOST_SN=$(dmidecode -s system-serial-number 2>/dev/null | tr -d '\\r\\n')");
            sb.AppendLine("        [ -z \"$BRAND\" ] && BRAND=$(dmidecode -s system-manufacturer 2>/dev/null | tr -d '\\r\\n')");
            sb.AppendLine("        [ -z \"$MODEL\" ] && MODEL=$(dmidecode -s system-product-name 2>/dev/null | tr -d '\\r\\n')");
            sb.AppendLine("    fi");
            sb.AppendLine("fi");
            sb.AppendLine("[ -z \"$HOST_SN\" ] && HOST_SN=\"UNKNOWN-SN\"");
            sb.AppendLine("[ -z \"$BRAND\" ] && BRAND=\"Generic Linux\"");
            sb.AppendLine("[ -z \"$MODEL\" ] && MODEL=\"Standard PC\"");
            sb.AppendLine();
            sb.AppendLine("# 3. CPU 处理器");
            sb.AppendLine("CPU_NAME=$(grep -m 1 \"model name\" /proc/cpuinfo 2>/dev/null | cut -d: -f2 | sed -e 's/^[ \\t]*//' | tr -d '\\r\\n')");
            sb.AppendLine("[ -z \"$CPU_NAME\" ] && CPU_NAME=$(uname -m 2>/dev/null)");
            sb.AppendLine();
            sb.AppendLine("# 4. 内存大小");
            sb.AppendLine("MEM_KB=$(grep -m 1 \"MemTotal:\" /proc/meminfo 2>/dev/null | awk '{print $2}')");
            sb.AppendLine("if [ -n \"$MEM_KB\" ]; then");
            sb.AppendLine("    RAM_GB=$(awk \"BEGIN {printf \\\"%.1f\\\", $MEM_KB/1048576}\")");
            sb.AppendLine("    RAM_STR=\"${RAM_GB} GB\"");
            sb.AppendLine("else");
            sb.AppendLine("    RAM_STR=\"未知\"");
            sb.AppendLine("fi");
            sb.AppendLine();
            sb.AppendLine("# 5. 硬盘信息 (过滤 loop 与 rom)");
            sb.AppendLine("DISK_STR=\"\"");
            sb.AppendLine("if command -v lsblk >/dev/null 2>&1; then");
            sb.AppendLine("    DISK_STR=$(lsblk -d -n -o MODEL,SIZE,TYPE 2>/dev/null | grep \"disk\" | awk '{$NF=\"\"; print $0}' | sed -e 's/[ \\t]*$//' | tr '\\n' ';' | sed -e 's/;$//' -e 's/;/; /g')");
            sb.AppendLine("elif [ -d \"/sys/block\" ]; then");
            sb.AppendLine("    for d in /sys/block/sd* /sys/block/nvme*n1; do");
            sb.AppendLine("        if [ -d \"$d\" ]; then");
            sb.AppendLine("            dev_name=$(basename \"$d\")");
            sb.AppendLine("            [ -f \"$d/device/model\" ] && d_model=$(cat \"$d/device/model\" 2>/dev/null | tr -d '\\r\\n')");
            sb.AppendLine("            [ -z \"$d_model\" ] && d_model=\"$dev_name\"");
            sb.AppendLine("            if [ -f \"$d/size\" ]; then");
            sb.AppendLine("                d_sec=$(cat \"$d/size\" 2>/dev/null)");
            sb.AppendLine("                d_gb=$(awk \"BEGIN {printf \\\"%.0f\\\", $d_sec*512/1073741824}\")");
            sb.AppendLine("                [ -n \"$DISK_STR\" ] && DISK_STR=\"$DISK_STR; \"");
            sb.AppendLine("                DISK_STR=\"$DISK_STR$d_model (${d_gb}GB)\"");
            sb.AppendLine("            fi");
            sb.AppendLine("        fi");
            sb.AppendLine("    done");
            sb.AppendLine("fi");
            sb.AppendLine();
            sb.AppendLine("# 6. IP 与 MAC 地址 (过滤 lo 和 docker/veth)");
            sb.AppendLine("IP_STR=\"\"");
            sb.AppendLine("MAC_STR=\"\"");
            sb.AppendLine("if command -v ip >/dev/null 2>&1; then");
            sb.AppendLine("    IP_STR=$(ip -o -4 addr show 2>/dev/null | awk '$2 !~ /^(lo|docker|veth|br-)/ {print $4}' | cut -d/ -f1 | tr '\\n' ';' | sed -e 's/;$//' -e 's/;/; /g')");
            sb.AppendLine("    MAC_STR=$(ip -o link show 2>/dev/null | awk '$2 !~ /^(lo|docker|veth|br-)/ {print $(NF-2)}' | tr '\\n' ';' | sed -e 's/;$//' -e 's/;/; /g')");
            sb.AppendLine("elif command -v ifconfig >/dev/null 2>&1; then");
            sb.AppendLine("    IP_STR=$(ifconfig 2>/dev/null | grep -E \"inet \" | grep -v \"127.0.0.1\" | awk '{print $2}' | sed -e 's/addr://' | tr '\\n' ';' | sed -e 's/;$//' -e 's/;/; /g')");
            sb.AppendLine("fi");
            sb.AppendLine();
            sb.AppendLine("# 7. OS 发行版");
            sb.AppendLine("OS_NAME=\"\"");
            sb.AppendLine("if [ -f \"/etc/os-release\" ]; then");
            sb.AppendLine("    OS_NAME=$(grep -m 1 \"^PRETTY_NAME=\" /etc/os-release 2>/dev/null | cut -d= -f2 | tr -d '\"\\r\\n')");
            sb.AppendLine("fi");
            sb.AppendLine("[ -z \"$OS_NAME\" ] && OS_NAME=$(uname -s -r -m 2>/dev/null)");
            sb.AppendLine();
            sb.AppendLine("# 8. 当前用户与采集时间");
            sb.AppendLine("USER_NAME=$(whoami 2>/dev/null || echo \"root\")");
            sb.AppendLine("COLLECT_TIME=$(date \"+%Y-%m-%d %H:%M:%S\" 2>/dev/null)");
            sb.AppendLine();
            sb.AppendLine("# 9. 输出文件名与 JSON");
            sb.AppendLine("CLEAN_SN=$(echo \"$HOST_SN\" | sed 's/[^a-zA-Z0-9_-]/_/g')");
            sb.AppendLine("OUT_FILE=\"$DATA_DIR/${HOST_NAME}_${CLEAN_SN}.asset.json\"");
            sb.AppendLine();
            sb.AppendLine("cat <<EOF > \"$OUT_FILE\"");
            sb.AppendLine("{");
            sb.AppendLine("  \"CollectorVersion\": \"3.0-UniversalShell\",");
            sb.AppendLine("  \"CollectorPlatform\": \"Linux (POSIX Shell)\",");
            sb.AppendLine("  \"CollectedAt\": \"$COLLECT_TIME\",");
            sb.AppendLine("  \"HostName\": \"$HOST_NAME\",");
            sb.AppendLine("  \"HostSN\": \"$HOST_SN\",");
            sb.AppendLine("  \"Brand\": \"$BRAND\",");
            sb.AppendLine("  \"Model\": \"$MODEL\",");
            sb.AppendLine("  \"DeviceType\": \"Linux测试终端/工控机\",");
            sb.AppendLine("  \"OS\": \"$OS_NAME\",");
            sb.AppendLine("  \"Processor\": \"$CPU_NAME\",");
            sb.AppendLine("  \"RAM\": \"$RAM_STR\",");
            sb.AppendLine("  \"HardDisk\": \"$DISK_STR\",");
            sb.AppendLine("  \"IPAddress\": \"$IP_STR\",");
            sb.AppendLine("  \"MacAddress\": \"$MAC_STR\",");
            sb.AppendLine("  \"OwnerName\": \"$USER_NAME\",");
            sb.AppendLine("  \"NetworkMode\": \"生产网隔离\"");
            sb.AppendLine("}");
            sb.AppendLine("EOF");
            sb.AppendLine();
            sb.AppendLine("echo \"SUCCESS: 资产信息已成功采集至: $OUT_FILE\"");
            return sb.ToString();
        }

        /// <summary>
        /// 导出完整离线采集器套装到指定目录（通常为工程师的 U 盘根目录）
        /// </summary>
        public void ExportCollectorPackage(string targetDirectory)
        {
            Directory.CreateDirectory(targetDirectory);

            // 1. 创建 engine 与 data 子目录
            string engineDir = Path.Combine(targetDirectory, "engine");
            Directory.CreateDirectory(engineDir);

            string dataDir = Path.Combine(targetDirectory, "data");
            Directory.CreateDirectory(dataDir);

            // 2. 写入 Windows 双击启动批处理 (ANSI / CP936)
            string batPath = Path.Combine(targetDirectory, "一键采集(Windows双击运行).bat");
            File.WriteAllText(batPath, GenerateWindowsBatchLauncher(), Encoding.GetEncoding(936));

            // 3. 写入 Linux 启动脚本 (纯 UTF-8，Unix LF)
            string shPath = Path.Combine(targetDirectory, "一键采集(Linux终端运行).sh");
            string shContent = GenerateLinuxCollectorScript().Replace("\r\n", "\n");
            File.WriteAllText(shPath, shContent, new UTF8Encoding(false));

            // 4. 写入核心 VBScript 引擎 (ANSI / CP936，CRLF，cscript 100% 兼容)
            string vbsPath = Path.Combine(engineDir, "collect_core.vbs");
            string vbsContent = GenerateCoreVbsScript().Replace("\r\n", "\n").Replace("\n", "\r\n");
            File.WriteAllText(vbsPath, vbsContent, Encoding.GetEncoding(936));

            // 5. 写入使用说明文档 (UTF-8)
            string readmePath = Path.Combine(targetDirectory, "快速使用指南.txt");
            string readme =
                "==============================================================================\r\n" +
                "       企业 IT 资产与隔离机台 - 离线合规巡检采集工具包 (V3.0 全兼容版)\r\n" +
                "==============================================================================\r\n\r\n" +
                "【适用环境】\r\n" +
                "• 生产网隔离车间、MES电脑、自动化测试台架、AOI测试机、CNC数控机台、工控平板\r\n" +
                "• 支持操作系统：Windows XP (32/64位)、Windows 7 (32/64位)、Windows 8/8.1、Windows 10/11\r\n" +
                "• 支持各类 Linux 发行版 (Ubuntu, CentOS, Debian, 银河麒麟, 统信UOS 等)\r\n" +
                "• 特性：零依赖、绿色免安装、无需网络、不向被测机写入任何注册表或残留文件\r\n\r\n" +
                "【使用步骤】\r\n" +
                "1. 将本 U 盘插入目标机台。\r\n" +
                "2. 若目标机为 Windows 系统：\r\n" +
                "   -> 直接双击运行【一键采集(Windows双击运行).bat】。\r\n" +
                "   -> 控制台将在 1~2 秒内完成采集，并提示 SUCCESS。\r\n" +
                "3. 若目标机为 Linux 系统：\r\n" +
                "   -> 打开终端执行：sh \"一键采集(Linux终端运行).sh\"。\r\n" +
                "4. 采集结果将自动保存在本 U 盘的【data】文件夹内（JSON 格式）。\r\n" +
                "5. 巡检完毕后拔出 U 盘，插回 IT 运维管理机，在系统点击【离线采集】工作台，选择 data 目录即可一键对账与批量入库！\r\n";
            File.WriteAllText(readmePath, readme, Encoding.UTF8);
        }

        #endregion

        #region 2. 离线数据包扫描、解析与台账智能比对

        /// <summary>
        /// 递归扫描指定目录下所有 .asset.json 与 .json 文件，解析并与数据库现有台账进行深度比对
        /// </summary>
        public async Task<List<OfflineCollectItem>> ScanOfflineDirectoryAsync(string directoryPath)
        {
            var results = new List<OfflineCollectItem>();
            if (!Directory.Exists(directoryPath)) return results;

            // 搜索所有 json 文件
            var files = Directory.GetFiles(directoryPath, "*.json", SearchOption.AllDirectories)
                .Where(f => !f.EndsWith("agent.json", StringComparison.OrdinalIgnoreCase))
                .ToList();

            foreach (var filePath in files)
            {
                try
                {
                    string json = await File.ReadAllTextAsync(filePath);
                    using var doc = JsonDocument.Parse(json);
                    var root = doc.RootElement;

                    var item = new OfflineCollectItem
                    {
                        FilePath = filePath,
                        HostName = GetJsonProp(root, "HostName"),
                        HostSN = GetJsonProp(root, "HostSN"),
                        Brand = GetJsonProp(root, "Brand"),
                        Model = GetJsonProp(root, "Model"),
                        DeviceType = GetJsonProp(root, "DeviceType", "台式机/工控机"),
                        OS = GetJsonProp(root, "OS"),
                        OSVersion = GetJsonProp(root, "OSVersion"),
                        Processor = GetJsonProp(root, "Processor"),
                        RAM = GetJsonProp(root, "RAM"),
                        MemoryDetail = GetJsonProp(root, "MemoryDetail"),
                        HardDisk = GetJsonProp(root, "HardDisk"),
                        DiskSerials = GetJsonProp(root, "DiskSerials"),
                        IPAddress = GetJsonProp(root, "IPAddress"),
                        MacAddress = GetJsonProp(root, "MacAddress"),
                        VideoController = GetJsonProp(root, "VideoController"),
                        BatteryHealth = GetJsonProp(root, "BatteryHealth"),
                        LastBootTime = GetJsonProp(root, "LastBootTime"),
                        OwnerName = GetJsonProp(root, "OwnerName"),
                        NetworkMode = GetJsonProp(root, "NetworkMode", "生产网隔离"),
                        CollectorVersion = GetJsonProp(root, "CollectorVersion", "3.0"),
                        CollectorPlatform = GetJsonProp(root, "CollectorPlatform", "Windows"),
                        CollectedAt = GetJsonProp(root, "CollectedAt", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"))
                    };

                    // 序列号清洗与去噪
                    if (string.IsNullOrWhiteSpace(item.HostSN) ||
                        item.HostSN.Contains("UNKNOWN", StringComparison.OrdinalIgnoreCase) ||
                        item.HostSN.Contains("Default", StringComparison.OrdinalIgnoreCase))
                    {
                        item.HostSN = "UNKNOWN-SN";
                    }

                    // 智能比对台账
                    await ReconcileItemWithLedgerAsync(item);
                    results.Add(item);
                }
                catch (Exception ex)
                {
                    results.Add(new OfflineCollectItem
                    {
                        FilePath = filePath,
                        Status = "❌ 解析失败",
                        StatusColor = "#EF4444",
                        StatusBg = "#18EF4444",
                        DriftDetails = "JSON格式错误或文件损坏：" + ex.Message
                    });
                }
            }

            return results;
        }

        private static string GetJsonProp(JsonElement root, string propName, string defaultValue = "")
        {
            if (root.TryGetProperty(propName, out var p) && p.ValueKind != JsonValueKind.Null)
            {
                return p.GetString() ?? defaultValue;
            }
            return defaultValue;
        }

        /// <summary>
        /// 离线采集项与存量台账深度比对（对齐资产编号、识别硬件漂移与未授权减配盗窃）
        /// </summary>
        private async Task ReconcileItemWithLedgerAsync(OfflineCollectItem item)
        {
            // 优先按物理身份匹配：HostSN / HostName / MacAddress
            Asset? existing = await _assetRepository.GetAssetByHostKeyAsync(item.HostName, item.HostSN, item.MacAddress);

            if (existing != null)
            {
                item.IsExistingInLedger = true;
                item.SwNo = existing.SwNo;
                item.Department = !string.IsNullOrWhiteSpace(existing.Department) ? existing.Department : "生产车间";
                item.ExistingLedgerDetail = $"台账资产：{existing.SwNo} ({existing.OwnerName} / {existing.Department}) [原配置: RAM {existing.RAM}, CPU {existing.Processor}]";

                // 硬件比对与减配检测
                var driftList = new List<string>();

                // 1. 内存比对与降级预警
                int oldRam = ExtractRamGb(existing.RAM);
                int newRam = ExtractRamGb(item.RAM);
                if (oldRam > 0 && newRam > 0)
                {
                    if (newRam < oldRam)
                    {
                        item.IsUnauthorizedDowngrade = true;
                        driftList.Add($"🚨【内存严重缩水】台账原为 {existing.RAM}，实测仅 {item.RAM} (疑似被私拆盗拔！)");
                    }
                    else if (newRam > oldRam)
                    {
                        item.IsHardwareDrift = true;
                        driftList.Add($"✨【内存扩容】由 {existing.RAM} 增加至 {item.RAM}");
                    }
                }

                // 2. 独立显卡比对与拆除预警
                bool hadDedicatedGpu = HasDedicatedGpu(existing.VideoController);
                bool hasDedicatedGpuNow = HasDedicatedGpu(item.VideoController);
                if (hadDedicatedGpu && !hasDedicatedGpuNow)
                {
                    item.IsUnauthorizedDowngrade = true;
                    driftList.Add($"🚨【独立显卡疑似被拆除】原显卡：{existing.VideoController}，实测未见独显！");
                }
                else if (!string.IsNullOrWhiteSpace(existing.VideoController) &&
                         !string.IsNullOrWhiteSpace(item.VideoController) &&
                         !string.Equals(existing.VideoController.Trim(), item.VideoController.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    item.IsHardwareDrift = true;
                    driftList.Add($"显卡变更：由 {existing.VideoController} 变为 {item.VideoController}");
                }

                // 3. CPU 变更
                if (!string.IsNullOrWhiteSpace(existing.Processor) &&
                    !string.IsNullOrWhiteSpace(item.Processor) &&
                    !existing.Processor.Trim().Equals(item.Processor.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    item.IsHardwareDrift = true;
                    driftList.Add($"处理器变更：由 {existing.Processor} 变为 {item.Processor}");
                }

                // 4. 硬盘容量与型号
                if (!string.IsNullOrWhiteSpace(existing.HardDisk) &&
                    !string.IsNullOrWhiteSpace(item.HardDisk) &&
                    !existing.HardDisk.Trim().Equals(item.HardDisk.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    item.IsHardwareDrift = true;
                    driftList.Add($"硬盘配置变更：由 {existing.HardDisk} 变为 {item.HardDisk}");
                }

                // 5. 操作系统变动
                if (!string.IsNullOrWhiteSpace(existing.OS) &&
                    !string.IsNullOrWhiteSpace(item.OS) &&
                    !existing.OS.Trim().Equals(item.OS.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    item.IsHardwareDrift = true;
                    driftList.Add($"操作系统重装/升级：由 {existing.OS} 变为 {item.OS}");
                }

                // 判定综合状态
                if (item.IsUnauthorizedDowngrade)
                {
                    item.Status = "🚨 减配预警";
                    item.StatusColor = "#EF4444"; // 红色
                    item.StatusBg = "#18EF4444";
                    item.DriftDetails = string.Join("; ", driftList);
                }
                else if (item.IsHardwareDrift)
                {
                    item.Status = "⚠️ 配置漂移";
                    item.StatusColor = "#F59E0B"; // 橙色
                    item.StatusBg = "#18F59E0B";
                    item.DriftDetails = string.Join("; ", driftList);
                }
                else
                {
                    item.Status = "✅ 账实一致";
                    item.StatusColor = "#10B981"; // 绿色
                    item.StatusBg = "#1810B981";
                    item.DriftDetails = "硬件配置与主台账记录完全吻合，可直接完成现场核验打卡";
                }
            }
            else
            {
                // 未登记的新资产
                item.IsExistingInLedger = false;
                item.Status = "✨ 新增设备";
                item.StatusColor = "#3B82F6"; // 蓝色
                item.StatusBg = "#183B82F6";
                item.SwNo = !string.IsNullOrWhiteSpace(item.HostName) ? item.HostName : ("SW-MES-" + DateTime.Now.ToString("yyMMddHHmm"));
                item.DriftDetails = "台账中未查询到同物理身份记录，将作为新资产登记并确立硬件基线";
            }
        }

        private static int ExtractRamGb(string? ramText)
        {
            if (string.IsNullOrWhiteSpace(ramText)) return 0;
            var num = new string(ramText.TakeWhile(c => char.IsDigit(c) || c == '.').ToArray());
            if (double.TryParse(num, out double val)) return (int)Math.Round(val);
            return 0;
        }

        private static bool HasDedicatedGpu(string? gpuText)
        {
            if (string.IsNullOrWhiteSpace(gpuText)) return false;
            return gpuText.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) ||
                   gpuText.Contains("GeForce", StringComparison.OrdinalIgnoreCase) ||
                   gpuText.Contains("RTX", StringComparison.OrdinalIgnoreCase) ||
                   gpuText.Contains("GTX", StringComparison.OrdinalIgnoreCase) ||
                   gpuText.Contains("Quadro", StringComparison.OrdinalIgnoreCase) ||
                   gpuText.Contains("Radeon", StringComparison.OrdinalIgnoreCase) ||
                   gpuText.Contains("Arc", StringComparison.OrdinalIgnoreCase);
        }

        #endregion

        #region 3. 批量入库与合流对账执行

        /// <summary>
        /// 批量将离线采集核验记录合流写入台账
        /// </summary>
        public async Task<(int Added, int Updated, int Failed, List<string> Messages)> BatchImportAsync(
            IEnumerable<OfflineCollectItem> items, string operatorName, bool preserveOwnerAndDept = true)
        {
            int added = 0;
            int updated = 0;
            int failed = 0;
            var messages = new List<string>();

            foreach (var item in items)
            {
                try
                {
                    if (item.IsExistingInLedger)
                    {
                        // 存量更新
                        var existing = await _assetRepository.GetAssetBySwNoAsync(item.SwNo) ??
                                       await _assetRepository.GetAssetByHostKeyAsync(item.HostName, item.HostSN, item.MacAddress);

                        if (existing != null)
                        {
                            existing.Processor = !string.IsNullOrWhiteSpace(item.Processor) ? item.Processor : existing.Processor;
                            existing.RAM = !string.IsNullOrWhiteSpace(item.RAM) ? item.RAM : existing.RAM;
                            existing.HardDisk = !string.IsNullOrWhiteSpace(item.HardDisk) ? item.HardDisk : existing.HardDisk;
                            existing.OS = !string.IsNullOrWhiteSpace(item.OS) ? item.OS : existing.OS;
                            existing.IPAddress = !string.IsNullOrWhiteSpace(item.IPAddress) ? item.IPAddress : existing.IPAddress;
                            existing.VideoController = !string.IsNullOrWhiteSpace(item.VideoController) ? item.VideoController : existing.VideoController;
                            existing.NetworkMode = "生产网隔离";
                            existing.LastAuditDate = DateTime.Now;
                            existing.AuditOperator = operatorName;

                            if (!preserveOwnerAndDept)
                            {
                                if (!string.IsNullOrWhiteSpace(item.OwnerName)) existing.OwnerName = item.OwnerName;
                                if (!string.IsNullOrWhiteSpace(item.Department)) existing.Department = item.Department;
                            }

                            string remark = item.IsHardwareDrift
                                ? $"【U盘离线采集】硬件配置漂移更新并完成核验打卡：{item.DriftDetails}"
                                : "【U盘离线采集】现场账实一致核验打卡，网络模式确认为生产网隔离";

                            await _assetRepository.UpdateAssetAsync(existing, remark, operatorName);
                            await _assetRepository.ApplyCompareResultAsync(existing.SwNo, "与台账一致", operatorName);
                            await _assetRepository.BatchMarkAuditedAsync(new List<string> { existing.SwNo }, operatorName, "U盘离线采集核验");

                            updated++;
                            messages.Add($"✅ 成功对账更新资产【{existing.SwNo}】({existing.HostName})");
                        }
                        else
                        {
                            failed++;
                            messages.Add($"❌ 未找到存量资产【{item.SwNo}】记录");
                        }
                    }
                    else
                    {
                        // 新资产入库
                        string finalSwNo = item.SwNo;
                        if (await _assetRepository.IsSwNoExistsAsync(finalSwNo))
                        {
                            finalSwNo = "SW-PRD-" + DateTime.Now.ToString("yyMMddHHmmss");
                        }

                        var newAsset = new Asset
                        {
                            SwNo = finalSwNo,
                            HostName = item.HostName,
                            HostSN = item.HostSN,
                            Brand = item.Brand,
                            Model = item.Model,
                            Processor = item.Processor,
                            RAM = item.RAM,
                            HardDisk = item.HardDisk,
                            OS = item.OS,
                            IPAddress = item.IPAddress,
                            MacAddress = item.MacAddress,
                            VideoController = item.VideoController,
                            Status = "在用",
                            Department = !string.IsNullOrWhiteSpace(item.Department) ? item.Department : "生产车间",
                            OwnerName = !string.IsNullOrWhiteSpace(item.OwnerName) ? item.OwnerName : "机台共用",
                            DeviceType = !string.IsNullOrWhiteSpace(item.DeviceType) ? item.DeviceType : "工控机",
                            NetworkMode = "生产网隔离",
                            LastAuditDate = DateTime.Now,
                            AuditOperator = operatorName
                        };

                        await _assetRepository.AddAssetAsync(newAsset, operatorName);
                        added++;
                        messages.Add($"✨ 成功新建生产网隔离资产【{finalSwNo}】({item.HostName})");
                    }
                }
                catch (Exception ex)
                {
                    failed++;
                    messages.Add($"❌ 处理资产【{item.HostName}】异常: {ex.Message}");
                }
            }

            return (added, updated, failed, messages);
        }

        /// <summary>
        /// 单个离线数据包导入兼容接口（保持对旧调用的向前兼容）
        /// </summary>
        public async Task<(bool Success, string Message)> ImportOfflinePackageAsync(string jsonFilePath, string operatorName)
        {
            if (!File.Exists(jsonFilePath)) return (false, "文件不存在：" + jsonFilePath);
            var items = await ScanOfflineDirectoryAsync(Path.GetDirectoryName(jsonFilePath) ?? "");
            var target = items.FirstOrDefault(x => x.FilePath.Equals(jsonFilePath, StringComparison.OrdinalIgnoreCase));
            if (target == null) return (false, "未能解析该数据包");

            var res = await BatchImportAsync(new[] { target }, operatorName);
            if (res.Added > 0 || res.Updated > 0) return (true, res.Messages.FirstOrDefault() ?? "导入成功");
            return (false, res.Messages.FirstOrDefault() ?? "导入失败");
        }

        #endregion
    }
}
