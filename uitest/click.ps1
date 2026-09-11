param([string]$AutoId = "btnChangePwd", [int]$WaitSec = 3)

$ErrorActionPreference = "Continue"
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type @"
using System;
using System.Runtime.InteropServices;
public class Mouse {
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint dwFlags, uint dx, uint dy, uint dwData, IntPtr dwExtraInfo);
    public static void Click(int x, int y) {
        SetCursorPos(x, y);
        mouse_event(0x0002, 0, 0, 0, IntPtr.Zero); // LEFTDOWN
        System.Threading.Thread.Sleep(60);
        mouse_event(0x0004, 0, 0, 0, IntPtr.Zero); // LEFTUP
    }
}
"@

$proc = Get-Process ITAssetManager -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $proc) { Write-Output "APP_NOT_RUNNING"; exit 1 }
$pid_target = $proc.Id
$root = [System.Windows.Automation.AutomationElement]::RootElement
$cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $pid_target)
$ws = $root.FindAll([System.Windows.Automation.TreeScope]::Children, $cond)
$main = $null
foreach ($w in $ws) { if ($w.Current.Name -like "BGX IT*") { $main = $w; break } }
if (-not $main) { Write-Output "MAIN_NOT_FOUND"; exit 1 }

$ccond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, $AutoId)
$btn = $main.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $ccond)
if (-not $btn) { Write-Output "BTN_NOT_FOUND: $AutoId"; exit 1 }

$rect = $btn.Current.BoundingRectangle
$cx = [int]($rect.X + $rect.Width / 2)
$cy = [int]($rect.Y + $rect.Height / 2)
Write-Output ("clicking " + $AutoId + " at " + $cx + "," + $cy)
[Mouse]::Click($cx, $cy)
Start-Sleep -Seconds $WaitSec

Write-Output "--- windows now ---"
foreach ($w in $ws) { } # stale; re-fetch
$ws = $root.FindAll([System.Windows.Automation.TreeScope]::Children, $cond)
foreach ($w in $ws) {
    Write-Output ("W: '" + $w.Current.Name + "' class='" + $w.Current.ClassName + "'")
}
