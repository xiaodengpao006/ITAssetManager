$ErrorActionPreference = 'Continue'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

$proc = Get-Process ITAssetManager -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $proc) { Write-Output 'APP_NOT_RUNNING'; exit 1 }
$root = [System.Windows.Automation.AutomationElement]::RootElement
$cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $proc.Id)
$ws = $root.FindAll([System.Windows.Automation.TreeScope]::Children, $cond)
if ($ws.Count -eq 0) { Write-Output 'NO_WINDOWS'; exit 0 }
$w = $ws.Item(0)
$all = $w.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
Write-Output ("descendants: " + $all.Count)
$n = 0
foreach ($c in $all) {
    $name = $c.Current.Name
    $ct = $c.Current.ControlType.ProgrammaticName -replace 'ControlType\.', ''
    $cls = $c.Current.ClassName
    Write-Output ("[{0}] '{1}' cls={2}" -f $ct, $name, $cls)
    $n++
    if ($n -ge 60) { Write-Output '...truncated'; break }
}
