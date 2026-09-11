$ErrorActionPreference = "Continue"
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type @"
using System;
using System.Runtime.InteropServices;
public class MV {
    [DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr h, int x, int y, int w, int hgt, bool repaint);
}
"@

$proc = Get-Process ITAssetManager -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $proc) { Write-Output "APP_NOT_RUNNING"; exit 1 }

$main = $null
for ($t = 0; $t -lt 6 -and -not $main; $t++) {
    $root = [System.Windows.Automation.AutomationElement]::RootElement
    $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $proc.Id)
    foreach ($w in $root.FindAll([System.Windows.Automation.TreeScope]::Children, $cond)) {
        if ($w.Current.Name -like "BGX IT*") { $main = $w; break }
    }
    if (-not $main) { Start-Sleep -Milliseconds 500 }
}
if (-not $main) { Write-Output "MAIN_NOT_FOUND"; exit 1 }

# 快照: id|type|x|y|w|h
function Snap($m) {
    $out = @()
    $all = $m.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
    foreach ($c in $all) {
        $t = $c.Current.ControlType.ProgrammaticName -replace 'ControlType\.',''
        if ($t -match 'Button|ComboBox|TextBox|DataGrid|Pane') {
            $r = $c.Current.BoundingRectangle
            if ($r.Width -gt 0 -and $r.Height -gt 0) {
                $out += ($c.Current.AutomationId + "|" + $t + "|" + [int]$r.X + "|" + [int]$r.Y + "|" + [int]$r.Width + "|" + [int]$r.Height)
            }
        }
    }
    return $out
}

$before = Snap $main
$wr = $main.Current.BoundingRectangle
[MV]::MoveWindow([IntPtr]$main.Current.NativeWindowHandle, [int]$wr.X, [int]$wr.Y, 1700, 950, $true) | Out-Null
Start-Sleep -Seconds 2

$root = [System.Windows.Automation.AutomationElement]::RootElement
$cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $proc.Id)
foreach ($w in $root.FindAll([System.Windows.Automation.TreeScope]::Children, $cond)) {
    if ($w.Current.Name -like "BGX IT*") { $main = $w; break }
}
$after = Snap $main

Write-Output ("count before=" + $before.Count + " after=" + $after.Count)
foreach ($line in $after) {
    $p = $line.Split("|")
    $moved = $false
    $prev = ""
    foreach ($b in $before) {
        $q = $b.Split("|")
        if ($q[0] -eq $p[0] -and $q[1] -eq $p[1]) { $prev = $b }
    }
    if ($prev) {
        $q = $prev.Split("|")
        $dx = [int]$p[2] - [int]$q[2]
        $dw = [int]$p[4] - [int]$q[4]
        if ($dx -ne 0 -or $dw -ne 0) {
            Write-Output ("[M] " + $p[1] + " '" + $p[0] + "' dx=" + $dx + " dw=" + $dw + " (" + $q[2] + "," + $q[3] + ") -> (" + $p[2] + "," + $p[3] + ")")
        }
    }
}
