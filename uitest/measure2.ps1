$ErrorActionPreference = "Continue"
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type @"
using System;
using System.Runtime.InteropServices;
public class W32 {
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr h, int x, int y, int w, int hgt, bool repaint);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
}
"@

$proc = Get-Process ITAssetManager -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $proc) { Write-Output "APP_NOT_RUNNING"; exit 1 }
$root = [System.Windows.Automation.AutomationElement]::RootElement
$cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $proc.Id)
$main = $null
foreach ($w in $root.FindAll([System.Windows.Automation.TreeScope]::Children, $cond)) {
    if ($w.Current.Name -like "BGX IT*") { $main = $w; break }
}
if (-not $main) { Write-Output "MAIN_NOT_FOUND"; exit 1 }

$h = [IntPtr]$main.Current.NativeWindowHandle
$wr = New-Object W32+RECT; $cr = New-Object W32+RECT
[W32]::GetWindowRect($h, [ref]$wr) | Out-Null
[W32]::GetClientRect($h, [ref]$cr) | Out-Null
Write-Output ("outer=" + ($wr.Right - $wr.Left) + "x" + ($wr.Bottom - $wr.Top) + "  client=" + ($cr.Right - $cr.Left) + "x" + ($cr.Bottom - $cr.Top))

function G($id) {
    $cc = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id)
    return $main.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cc)
}
$g = G "dataGridView1"
$db = G "btnDashboard"
if ($g) { $r = $g.Current.BoundingRectangle; Write-Output ("grid:    (" + [int]$r.X + "," + [int]$r.Y + " " + [int]$r.Width + "x" + [int]$r.Height + ")") }
if ($db) { $r = $db.Current.BoundingRectangle; Write-Output ("btnDash: (" + [int]$r.X + "," + [int]$r.Y + " " + [int]$r.Width + "x" + [int]$r.Height + ")") }

# 拉大到 1500x900 看布局响应
[W32]::MoveWindow($h, $wr.Left, $wr.Top, 1500, 900, $true) | Out-Null
Start-Sleep -Seconds 2
[W32]::GetWindowRect($h, [ref]$wr) | Out-Null
[W32]::GetClientRect($h, [ref]$cr) | Out-Null
Write-Output ("after move: outer=" + ($wr.Right - $wr.Left) + "x" + ($wr.Bottom - $wr.Top) + " client=" + ($cr.Right - $cr.Left) + "x" + ($cr.Bottom - $cr.Top))
$root = [System.Windows.Automation.AutomationElement]::RootElement
$cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $proc.Id)
foreach ($w in $root.FindAll([System.Windows.Automation.TreeScope]::Children, $cond)) {
    if ($w.Current.Name -like "BGX IT*") { $main = $w; break }
}
$g = G "dataGridView1"; $db = G "btnDashboard"
if ($g) { $r = $g.Current.BoundingRectangle; Write-Output ("after grid:    (" + [int]$r.X + "," + [int]$r.Y + " " + [int]$r.Width + "x" + [int]$r.Height + ")") }
if ($db) { $r = $db.Current.BoundingRectangle; Write-Output ("after btnDash: (" + [int]$r.X + "," + [int]$r.Y + " " + [int]$r.Width + "x" + [int]$r.Height + ")") }
