$ErrorActionPreference = "Stop"
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

$proc = Get-Process ITAssetManager -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $proc) { Write-Output "ITAssetManager.exe not running"; exit 1 }
$pid_target = $proc.Id

function Get-ProcWindows {
    $root = [System.Windows.Automation.AutomationElement]::RootElement
    $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $pid_target)
    return $root.FindAll([System.Windows.Automation.TreeScope]::Children, $cond)
}

function Find-WindowByTitle([string]$titleLike) {
    foreach ($w in (Get-ProcWindows)) {
        if ($w.Current.Name -like "*$titleLike*") { return $w }
    }
    return $null
}

function Find-Control($parent, [string]$autoId) {
    $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, $autoId)
    return $parent.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
}

function Invoke-Click($el) {
    $p = $null
    if ($el.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern, [ref]$p)) {
        ($p -as [System.Windows.Automation.InvokePattern]).Invoke()
    }
}

function Close-Window($w) {
    $p = $null
    if ($w.TryGetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern, [ref]$p)) {
        ($p -as [System.Windows.Automation.WindowPattern]).Close()
    }
}

function Set-EditText($edit, [string]$text) {
    $p = $null
    if ($edit.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern, [ref]$p)) {
        ($p -as [System.Windows.Automation.ValuePattern]).SetValue($text)
    }
}

function Get-NewDialog($mainWindow) {
    foreach ($w in (Get-ProcWindows)) {
        if ($w.Current.Name -ne $mainWindow.Current.Name -and $w.Current.ClassName -match "WindowsForms") { return $w }
    }
    return $null
}

Write-Output "== 1. LOGIN =="
$login = (Get-ProcWindows | Where-Object { $_.Current.ClassName -match "WindowsForms" } | Select-Object -First 1)
if (-not $login) { Write-Output "login window not found"; exit 1 }
Set-EditText (Find-Control $login "txtUsername") "admin"
Set-EditText (Find-Control $login "txtPassword") "12345678"
Invoke-Click (Find-Control $login "btnLogin")
Start-Sleep -Seconds 5

$main = Find-WindowByTitle "BGX IT"
if (-not $main) { Write-Output "main window not found after login"; exit 1 }
Write-Output ("main title: " + $main.Current.Name)

Write-Output "`n== 2. KPI CARDS =="
foreach ($id in @("lblTotal","lblInUse","lblInStock","lblSpare","lblRetired","lblSuspicious")) {
    $el = Find-Control $main $id
    if ($el) { Write-Output ("  {0} = '{1}'" -f $id, $el.Current.Name) }
}

Write-Output "`n== 3. FEATURE DIALOGS =="
$features = @(
    @{ Id="btnDashboard";      Name="dashboard" },
    @{ Id="btnAssetDiscovery"; Name="asset-discovery" },
    @{ Id="btnRecycleBin";     Name="recycle-bin" },
    @{ Id="btnInventoryMgmt";  Name="inventory" },
    @{ Id="btnKnowledgeBase";  Name="knowledge-base" },
    @{ Id="btnUserMgmt";       Name="user-mgmt" },
    @{ Id="btnNetwork";        Name="network-devices" },
    @{ Id="btnDict";           Name="dict-mgmt" },
    @{ Id="btnChangePwd";      Name="change-pwd" }
)

foreach ($f in $features) {
    try {
        $main = Find-WindowByTitle "BGX IT"
        if (-not $main) { Write-Output ("[SKIP] " + $f.Name + ": main gone"); continue }
        $btn = Find-Control $main $f.Id
        if (-not $btn) { Write-Output ("[FAIL] " + $f.Name + ": btn " + $f.Id + " not found"); continue }

        Invoke-Click $btn
        Start-Sleep -Seconds 3

        $opened = Get-NewDialog $main
        if ($opened) {
            $names = @()
            $all = $opened.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
            foreach ($c in $all) {
                if ($c.Current.Name) { $names += $c.Current.Name }
                if ($names.Count -ge 10) { break }
            }
            Write-Output ("[OK] " + $f.Name + " -> '" + $opened.Current.Name + "' controls: " + ($names -join " | "))
            Close-Window $opened
            Start-Sleep -Seconds 1
        } else {
            Write-Output ("[?] " + $f.Name + ": no dialog detected")
        }
    } catch {
        Write-Output ("[ERR] " + $f.Name + ": " + $_.Exception.Message)
    }
}

Write-Output "`n== 4. ADD-ASSET FORM =="
try {
    $main = Find-WindowByTitle "BGX IT"
    $btn = Find-Control $main "button3"
    if ($btn) {
        Invoke-Click $btn
        Start-Sleep -Seconds 3
        $opened = Get-NewDialog $main
        if ($opened) {
            Write-Output ("[OK] add-asset opened: '" + $opened.Current.Name + "'")
            $cmb = Find-Control $opened "cmbDeviceType"
            if ($cmb) {
                $lp = $null
                if ($cmb.TryGetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern, [ref]$lp)) {
                    ($lp -as [System.Windows.Automation.ExpandCollapsePattern]).Expand()
                    Start-Sleep -Milliseconds 800
                    $items = $opened.FindAll([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::ListItem)))
                    Write-Output ("  device-type dropdown items: " + $items.Count)
                } else {
                    Write-Output ("  cmbDeviceType expand pattern not available")
                }
            }
            Close-Window $opened
        } else {
            Write-Output "[?] add-asset dialog not detected"
        }
    } else {
        Write-Output "[FAIL] button3 not found"
    }
} catch { Write-Output ("[ERR] add-asset: " + $_.Exception.Message) }

Write-Output "`n== DONE =="
