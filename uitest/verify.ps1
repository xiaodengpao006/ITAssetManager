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
    if (-not $parent) { return $null }
    $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, $autoId)
    return $parent.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
}
function Invoke-Click($el) {
    if (-not $el) { return $false }
    $p = $null
    if ($el.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern, [ref]$p)) {
        ($p -as [System.Windows.Automation.InvokePattern]).Invoke(); return $true
    }
    return $false
}
function Close-Window($w) {
    if (-not $w) { return }
    $p = $null
    if ($w.TryGetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern, [ref]$p)) {
        ($p -as [System.Windows.Automation.WindowPattern]).Close()
    }
}
function Set-EditText($edit, [string]$text) {
    if (-not $edit) { return $false }
    $p = $null
    if ($edit.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern, [ref]$p)) {
        ($p -as [System.Windows.Automation.ValuePattern]).SetValue($text); return $true
    }
    return $false
}

Write-Output "== 1. FIND LOGIN =="
$login = $null
for ($i = 0; $i -lt 10 -and -not $login; $i++) {
    foreach ($w in (Get-ProcWindows)) {
        if (Find-Control $w "txtUsername") { $login = $w; break }
    }
    if (-not $login) { Start-Sleep -Milliseconds 700 }
}
if (-not $login) { Write-Output "LOGIN_NOT_FOUND"; exit 1 }
Write-Output ("login window: " + $login.Current.Name)

Write-Output "== 2. LOGIN =="
Set-EditText (Find-Control $login "txtUsername") "admin"
Set-EditText (Find-Control $login "txtPassword") "12345678"
Invoke-Click (Find-Control $login "btnLogin")
Start-Sleep -Seconds 4

$main = $null
for ($i = 0; $i -lt 15 -and -not $main; $i++) {
    foreach ($w in (Get-ProcWindows)) {
        if ($w.Current.Name -like "BGX IT*" -and (Find-Control $w "lblTotal")) { $main = $w; break }
    }
    if (-not $main) { Start-Sleep -Seconds 1 }
}
if (-not $main) { Write-Output "MAIN_NOT_FOUND"; exit 1 }
Write-Output ("main: " + $main.Current.Name)

Write-Output "== 3. KPI (data loaded?) =="
foreach ($id in @("lblTotal","lblInUse","lblInStock","lblSpare","lblRetired","lblSuspicious")) {
    $el = Find-Control $main $id
    if ($el) { Write-Output ("  " + $id + " = " + $el.Current.Name) }
}

Write-Output "`n== 4. FEATURES =="
$features = @(
    "btnDashboard","btnAssetDiscovery","btnRecycleBin","btnInventoryMgmt","btnKnowledgeBase",
    "btnUserMgmt","btnNetwork","btnDict","btnChangePwd","button3","btnBatchImport"
)
foreach ($id in $features) {
    $btn = Find-Control $main $id
    if (-not $btn) { Write-Output ("[MISS] " + $id); continue }
    Invoke-Click $btn
    Start-Sleep -Seconds 3
    $opened = $null
    foreach ($w in (Get-ProcWindows)) {
        if ($w.Current.Name -ne $main.Current.Name -and $w.Current.ClassName -match "WindowsForms") { $opened = $w; break }
    }
    if ($opened) {
        Write-Output ("[OPEN] " + $id + " -> '" + $opened.Current.Name + "'")
        Close-Window $opened
        Start-Sleep -Seconds 1
    } else {
        Write-Output ("[NO-DLG] " + $id)
    }
}

Write-Output "`n== DONE =="
