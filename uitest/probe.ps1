$ErrorActionPreference = "Continue"
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

$proc = Get-Process ITAssetManager -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $proc) { Write-Output "APP_NOT_RUNNING"; exit 1 }
$pid_target = $proc.Id

function Get-ProcWindows {
    $root = [System.Windows.Automation.AutomationElement]::RootElement
    $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $pid_target)
    return $root.FindAll([System.Windows.Automation.TreeScope]::Children, $cond)
}
function Find-Control($parent, [string]$autoId) {
    $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, $autoId)
    return $parent.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
}

$main = $null
foreach ($w in (Get-ProcWindows)) {
    if ($w.Current.Name -like "BGX IT*") { $main = $w; break }
}
Write-Output ("main: " + $main.Current.Name)
$btn = Find-Control $main "btnChangePwd"
$p = $null
if ($btn.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern, [ref]$p)) {
    ($p -as [System.Windows.Automation.InvokePattern]).Invoke()
    Write-Output "clicked btnChangePwd"
}
Start-Sleep -Seconds 3
Write-Output "--- windows after click ---"
foreach ($w in (Get-ProcWindows)) {
    Write-Output ("W: '" + $w.Current.Name + "' class='" + $w.Current.ClassName + "' enabled=" + $w.Current.IsEnabled)
}
