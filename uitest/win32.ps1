param([string]$AutoId = "btnChangePwd")

$ErrorActionPreference = "Continue"
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type @"
using System;
using System.Text;
using System.Runtime.InteropServices;
public class Win32 {
    public delegate bool EnumProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr lParam);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder sb, int max);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint f, uint dx, uint dy, uint d, IntPtr e);
    public static void Click(int x, int y) {
        SetCursorPos(x, y);
        mouse_event(0x0002, 0, 0, 0, IntPtr.Zero);
        System.Threading.Thread.Sleep(60);
        mouse_event(0x0004, 0, 0, 0, IntPtr.Zero);
    }
}
"@

$proc = Get-Process ITAssetManager -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $proc) { Write-Output "APP_NOT_RUNNING"; exit 1 }
$targetPid = $proc.Id

function List-Windows {
    $found = @()
    $cb = [Win32+EnumProc]{ param($h, $l)
        [uint32]$p = 0
        [Win32]::GetWindowThreadProcessId($h, [ref]$p) | Out-Null
        if ($p -eq $targetPid) {
            $sb = New-Object System.Text.StringBuilder 256
            [Win32]::GetWindowText($h, $sb, 256) | Out-Null
            $script:found += ("hWnd=0x{0:X} vis={1} title='{2}'" -f $h.ToInt64(), [Win32]::IsWindowVisible($h), $sb.ToString())
        }
        return $true
    }
    [Win32]::EnumWindows($cb, [IntPtr]::Zero) | Out-Null
    return $found
}

Write-Output "--- windows BEFORE click ---"
(List-Windows) | ForEach-Object { Write-Output $_ }

# 前台 + 点击
$root = [System.Windows.Automation.AutomationElement]::RootElement
$cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $targetPid)
$main = $null
foreach ($w in $root.FindAll([System.Windows.Automation.TreeScope]::Children, $cond)) {
    if ($w.Current.Name -like "BGX IT*") { $main = $w; break }
}
if (-not $main) { Write-Output "MAIN_NOT_FOUND"; exit 1 }
[Win32]::SetForegroundWindow([IntPtr]$main.Current.NativeWindowHandle) | Out-Null
Start-Sleep -Milliseconds 400

$ccond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, $AutoId)
$btn = $main.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $ccond)
$rect = $btn.Current.BoundingRectangle
$cx = [int]($rect.X + $rect.Width/2); $cy = [int]($rect.Y + $rect.Height/2)
Write-Output ("click " + $AutoId + " @ " + $cx + "," + $cy)
[Win32]::Click($cx, $cy)
Start-Sleep -Seconds 3

Write-Output "--- windows AFTER click ---"
(List-Windows) | ForEach-Object { Write-Output $_ }
