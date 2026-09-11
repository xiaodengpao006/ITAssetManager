Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

$root = [System.Windows.Automation.AutomationElement]::RootElement
$cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $pid)
$windows = $root.FindAll([System.Windows.Automation.TreeScope]::Children, $cond)
Write-Output "=== 顶层窗口 ==="
foreach ($w in $windows) {
    Write-Output ("Window: '{0}' Class='{1}'" -f $w.Current.Name, $w.Current.ClassName)
}

# 登录窗控件树
$login = $null
foreach ($w in $windows) {
    if ($w.Current.ClassName -match "WindowsForms") { $login = $w; break }
}
if ($login) {
    Write-Output "=== 登录窗控件 ==="
    $all = $login.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
    foreach ($c in $all) {
        $t = $c.Current.ControlType.ProgrammaticName -replace 'ControlType\.',''
        $n = $c.Current.Name
        if ($n -or $t -match 'Edit|Button') {
            Write-Output ("  {0} | Name='{1}' | AutoId='{2}'" -f $t, $n, $c.Current.AutomationId)
        }
    }
}
