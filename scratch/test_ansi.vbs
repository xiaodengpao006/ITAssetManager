' ==============================================================================
' 企业 IT 资产离线采集核心引擎 (零依赖纯原生 VBScript，兼容 XP / 7 / 8 / 10 / 11 / 工控平板)
' ==============================================================================
On Error Resume Next

Dim objWMIService, objNetwork, objFSO
Dim hostName, userName, osName, osVersion, osArch, installDate, lastBootTime
Dim colOS, objOS, colProcArch, objProcArch
Dim colCS, objCS, brand, model, totalRamBytes
Dim colBIOS, objBIOS, hostSN, biosVersion
Dim colCPU, objCPU, cpuName, cpuCores, cpuLogical
Dim colMem, objMem, ramTotalBytes, ramSlotsCount, ramDetails, capBytes, capGB
Dim colDisks, objDisk, diskSummary, diskSerials, dModel, dSizeGB, dSerial
Dim colNIC, objNIC, ipList, macList, arrIP, i, ipVal
Dim colGPU, objGPU, gpuList, gName
Dim colBattery, objBattery, hasBattery, batteryHealth
Dim devType, finalRamGB, ramStr, json
Dim scriptDir, outDir, cleanSN, outFileName, outFilePath, objStream

Set objNetwork = CreateObject("WScript.Network")
Set objFSO = CreateObject("Scripting.FileSystemObject")
Set objWMIService = GetObject("winmgmts:{impersonationLevel=impersonate}!\\.\root\cimv2")

If Err.Number <> 0 Then
    WScript.Echo "ERROR: 无法连接 WMI 服务 (错误代码: " & Hex(Err.Number) & ")"
    WScript.Quit 1
End If

' 1. 主机名与系统基本信息
hostName = objNetwork.ComputerName
userName = objNetwork.UserName

Set colOS = objWMIService.ExecQuery("Select Caption, Version, OSArchitecture, InstallDate, LastBootUpTime From Win32_OperatingSystem")
For Each objOS in colOS
    osName = Trim(objOS.Caption)
    osVersion = Trim(objOS.Version)
    osArch = Trim(objOS.OSArchitecture)
    lastBootTime = FormatWmiDate(objOS.LastBootUpTime)
    installDate = FormatWmiDate(objOS.InstallDate)
Next

' XP/2003 降级兼容：Win32_OperatingSystem 无 OSArchitecture 属性
If osArch = "" Then
    Set colProcArch = objWMIService.ExecQuery("Select AddressWidth From Win32_Processor")
    For Each objProcArch in colProcArch
        If objProcArch.AddressWidth = 64 Then
            osArch = "64-bit"
        Else
            osArch = "32-bit"
        End If
        Exit For
    Next
End If

' 2. 品牌与电脑型号
totalRamBytes = 0
Set colCS = objWMIService.ExecQuery("Select Manufacturer, Model, TotalPhysicalMemory From Win32_ComputerSystem")
For Each objCS in colCS
    brand = Trim(objCS.Manufacturer)
    model = Trim(objCS.Model)
    totalRamBytes = CDbl(objCS.TotalPhysicalMemory)
Next

' 3. 主板 BIOS 序列号
hostSN = ""
Set colBIOS = objWMIService.ExecQuery("Select SerialNumber, SMBIOSBIOSVersion, ReleaseDate From Win32_BIOS")
For Each objBIOS in colBIOS
    hostSN = Trim(objBIOS.SerialNumber)
    biosVersion = Trim(objBIOS.SMBIOSBIOSVersion)
Next

If hostSN = "" Or InStr(LCase(hostSN), "o.e.m") > 0 Or InStr(LCase(hostSN), "default") > 0 Or InStr(LCase(hostSN), "none") > 0 Or hostSN = "0123456789" Then
    hostSN = "UNKNOWN-SN"
End If

' 4. CPU 处理器
cpuName = ""
Set colCPU = objWMIService.ExecQuery("Select Name, NumberOfCores, NumberOfLogicalProcessors From Win32_Processor")
For Each objCPU in colCPU
    cpuName = Trim(objCPU.Name)
    cpuCores = objCPU.NumberOfCores
    cpuLogical = objCPU.NumberOfLogicalProcessors
    Exit For
Next

' 5. 内存大小与插槽明细
ramTotalBytes = 0
ramSlotsCount = 0
ramDetails = ""
Set colMem = objWMIService.ExecQuery("Select Capacity, Speed, DeviceLocator From Win32_PhysicalMemory")
For Each objMem in colMem
    capBytes = CDbl(objMem.Capacity)
    ramTotalBytes = ramTotalBytes + capBytes
    ramSlotsCount = ramSlotsCount + 1
    capGB = Round(capBytes / 1073741824, 1)
    If ramDetails <> "" Then ramDetails = ramDetails & "; "
    ramDetails = ramDetails & Trim(objMem.DeviceLocator) & ": " & capGB & "GB"
    If objMem.Speed > 0 Then ramDetails = ramDetails & " @" & objMem.Speed & "MHz"
Next

If ramTotalBytes > 0 Then
    finalRamGB = Round(ramTotalBytes / 1073741824, 1)
ElseIf totalRamBytes > 0 Then
    finalRamGB = Round(totalRamBytes / 1073741824, 1)
Else
    finalRamGB = 0
End If
ramStr = CStr(finalRamGB) & " GB"

' 6. 硬盘信息 (型号 + 容量 + 序列号)
diskSummary = ""
diskSerials = ""
Set colDisks = objWMIService.ExecQuery("Select Model, Size, SerialNumber, InterfaceType From Win32_DiskDrive")
For Each objDisk in colDisks
    dModel = Trim(objDisk.Model)
    dSizeGB = Round(CDbl(objDisk.Size) / 1073741824, 0)
    dSerial = Trim(objDisk.SerialNumber)
    If dModel <> "" Then
        If diskSummary <> "" Then diskSummary = diskSummary & "; "
        diskSummary = diskSummary & dModel & " (" & dSizeGB & "GB)"
        If dSerial <> "" Then
            If diskSerials <> "" Then diskSerials = diskSerials & "; "
            diskSerials = diskSerials & dSerial
        End If
    End If
Next

' 7. 网络适配器 (IP 与 MAC)
ipList = ""
macList = ""
Set colNIC = objWMIService.ExecQuery("Select IPAddress, MACAddress, IPEnabled From Win32_NetworkAdapterConfiguration Where IPEnabled=True")
For Each objNIC in colNIC
    If Not IsNull(objNIC.IPAddress) Then
        arrIP = objNIC.IPAddress
        For i = 0 To UBound(arrIP)
            ipVal = arrIP(i)
            If InStr(ipVal, ".") > 0 And ipVal <> "127.0.0.1" And Left(ipVal, 7) <> "169.254" Then
                If ipList <> "" Then ipList = ipList & "; "
                ipList = ipList & ipVal
            End If
        Next
    End If
    If Not IsNull(objNIC.MACAddress) And Trim(objNIC.MACAddress) <> "" Then
        If macList <> "" Then macList = macList & "; "
        macList = macList & Trim(objNIC.MACAddress)
    End If
Next

' 8. 显卡
gpuList = ""
Set colGPU = objWMIService.ExecQuery("Select Name From Win32_VideoController")
For Each objGPU in colGPU
    gName = Trim(objGPU.Name)
    If gName <> "" Then
        If gpuList <> "" Then gpuList = gpuList & "; "
        gpuList = gpuList & gName
    End If
Next

' 9. 电池与设备类型判定
hasBattery = False
batteryHealth = ""
Set colBattery = objWMIService.ExecQuery("Select EstimatedChargeRemaining, BatteryStatus From Win32_Battery")
For Each objBattery in colBattery
    hasBattery = True
    batteryHealth = "电量: " & objBattery.EstimatedChargeRemaining & "%"
Next

devType = "台式机/工控机"
If hasBattery Then
    If InStr(LCase(model), "pad") > 0 Or InStr(LCase(model), "tablet") > 0 Or InStr(LCase(model), "surface") > 0 Then
        devType = "工控平板"
    Else
        devType = "笔记本"
    End If
ElseIf InStr(LCase(model), "server") > 0 Or InStr(LCase(osName), "server") > 0 Then
    devType = "服务器"
End If

' 10. 组装 JSON
json = "{" & vbCrLf
json = json & "  ""CollectorVersion"": ""3.0-UniversalVBS""," & vbCrLf
json = json & "  ""CollectorPlatform"": ""Windows (VBScript/WMI)""," & vbCrLf
json = json & "  ""CollectedAt"": """ & Now() & """," & vbCrLf
json = json & "  ""HostName"": """ & EscapeJson(hostName) & """," & vbCrLf
json = json & "  ""HostSN"": """ & EscapeJson(hostSN) & """," & vbCrLf
json = json & "  ""Brand"": """ & EscapeJson(brand) & """," & vbCrLf
json = json & "  ""Model"": """ & EscapeJson(model) & """," & vbCrLf
json = json & "  ""DeviceType"": """ & EscapeJson(devType) & """," & vbCrLf
json = json & "  ""OS"": """ & EscapeJson(osName) & " " & EscapeJson(osArch) & """," & vbCrLf
json = json & "  ""OSVersion"": """ & EscapeJson(osVersion) & """," & vbCrLf
json = json & "  ""Processor"": """ & EscapeJson(cpuName) & """," & vbCrLf
json = json & "  ""RAM"": """ & EscapeJson(ramStr) & """," & vbCrLf
json = json & "  ""MemoryDetail"": """ & EscapeJson(ramDetails) & """," & vbCrLf
json = json & "  ""HardDisk"": """ & EscapeJson(diskSummary) & """," & vbCrLf
json = json & "  ""DiskSerials"": """ & EscapeJson(diskSerials) & """," & vbCrLf
json = json & "  ""IPAddress"": """ & EscapeJson(ipList) & """," & vbCrLf
json = json & "  ""MacAddress"": """ & EscapeJson(macList) & """," & vbCrLf
json = json & "  ""VideoController"": """ & EscapeJson(gpuList) & """," & vbCrLf
json = json & "  ""BatteryHealth"": """ & EscapeJson(batteryHealth) & """," & vbCrLf
json = json & "  ""LastBootTime"": """ & EscapeJson(lastBootTime) & """," & vbCrLf
json = json & "  ""OwnerName"": """ & EscapeJson(userName) & """," & vbCrLf
json = json & "  ""NetworkMode"": ""生产网隔离""" & vbCrLf
json = json & "}"

' 保存到输出文件
scriptDir = objFSO.GetParentFolderName(WScript.ScriptFullName)
outDir = objFSO.BuildPath(scriptDir, "data")
If Not objFSO.FolderExists(outDir) Then
    objFSO.CreateFolder(outDir)
End If

cleanSN = Replace(hostSN, "/", "_")
cleanSN = Replace(cleanSN, "\", "_")
cleanSN = Replace(cleanSN, ":", "_")
cleanSN = Replace(cleanSN, "*", "_")
cleanSN = Replace(cleanSN, "?", "_")
cleanSN = Replace(cleanSN, Chr(34), "_")
cleanSN = Replace(cleanSN, "<", "_")
cleanSN = Replace(cleanSN, ">", "_")
cleanSN = Replace(cleanSN, "|", "_")
cleanSN = Replace(cleanSN, " ", "")

outFileName = hostName & "_" & cleanSN & ".asset.json"
outFilePath = objFSO.BuildPath(outDir, outFileName)

' 使用 ADODB.Stream 写入 UTF-8
Set objStream = CreateObject("ADODB.Stream")
objStream.Type = 2 ' adTypeText
objStream.Charset = "utf-8"
objStream.Open
objStream.WriteText json
objStream.SaveToFile outFilePath, 2 ' adSaveCreateOverWrite
objStream.Close

WScript.Echo "SUCCESS: 资产信息已成功采集至: " & outFilePath

' ==============================================================================
' 辅助函数
' ==============================================================================
Function EscapeJson(str)
    If IsNull(str) Or str = "" Then
        EscapeJson = ""
        Exit Function
    End If
    Dim res
    res = Replace(str, "\", "\\")
    res = Replace(res, Chr(34), "\" & Chr(34))
    res = Replace(res, vbCrLf, "\n")
    res = Replace(res, vbCr, "\n")
    res = Replace(res, vbLf, "\n")
    res = Replace(res, vbTab, "\t")
    EscapeJson = res
End Function

Function FormatWmiDate(wmiDate)
    If IsNull(wmiDate) Or Len(wmiDate) < 14 Then
        FormatWmiDate = ""
        Exit Function
    End If
    FormatWmiDate = Mid(wmiDate, 1, 4) & "-" & Mid(wmiDate, 5, 2) & "-" & Mid(wmiDate, 7, 2) & " " & Mid(wmiDate, 9, 2) & ":" & Mid(wmiDate, 11, 2) & ":" & Mid(wmiDate, 13, 2)
End Function
