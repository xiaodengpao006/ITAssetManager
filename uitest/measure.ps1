$ErrorActionPreference = "Continue"
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

$proc = Get-Process ITAssetManager -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $proc) { Write-Output "APP_NOT_RUNNING"; exit 1 }
$root = [System.Windows.Automation.AutomationElement]::RootElement
$cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $proc.Id)

$main = $null
$ws = $root.FindAll([System.Windows.Automation.TreeScope]::Children, $cond)
foreach ($w in $ws) {
    if ($w.Current.Name -like "BGX IT*") { $main = $w; break }
}
if (-not $main) { Write-Output "MAIN_NOT_FOUND"; exit 1 }

$wrect = $main.Current.BoundingRectangle
Write-Output ("window: (" + [int]$wrect.X + "," + [int]$wrect.Y + " " + [int]$wrect.Width + "x" + [int]$wrect.Height + ")")

function G($id) {
    $cc = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, $id)
    return $main.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cc)
}

$g = G "dataGridView1"
$db = G "btnDashboard"
if ($g) { $r = $g.Current.BoundingRectangle; Write-Output ("grid:    (" + [int]$r.X + "," + [int]$r.Y + " " + [int]$r.Width + "x" + [int]$r.Height + ")") }
if ($db) { $r = $db.Current.BoundingRectangle; Write-Output ("btnDash: (" + [int]$r.X + "," + [int]$r.Y + " " + [int]$r.Width + "x" + [int]$r.Height + ")") }
if ($g -and $db) {
    $a = $g.Current.BoundingRectangle; $b = $db.Current.BoundingRectangle
    $ov = ($a.X -lt ($b.X + $b.Width)) -and ($b.X -lt ($a.X + $a.Width)) -and ($a.Y -lt ($b.Y + $b.Height)) -and ($b.Y -lt ($a.Y + $a.Height))
    Write-Output ("overlap(grid,btn) = " + $ov)
}

$wp = $null
if ($main.TryGetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern, [ref]$wp)) {
    Write-Output ("canResize = " + ($wp -as [System.Windows.Automation.WindowPattern]).Current.CanResize)
}
