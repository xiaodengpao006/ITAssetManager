Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
$p = Get-Process ITAssetManager -ErrorAction SilentlyContinue | Select-Object -First 1
Write-Output ("pid=" + $p.Id + " mainWindow=" + $p.MainWindowTitle)
$root = [System.Windows.Automation.AutomationElement]::RootElement
$cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $p.Id)
$ws = $root.FindAll([System.Windows.Automation.TreeScope]::Children, $cond)
Write-Output ("windows: " + $ws.Count)
foreach ($w in $ws) {
    Write-Output ("W: '" + $w.Current.Name + "' class=" + $w.Current.ClassName)
    $all = $w.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
    $n = 0
    foreach ($c in $all) {
        $t = $c.Current.ControlType.ProgrammaticName -replace 'ControlType\.',''
        $n2 = $c.Current.Name; $aid = $c.Current.AutomationId
        if ($aid -or $t -match 'Edit|Button|Combo') {
            Write-Output ("   " + $t + " id='" + $aid + "' name='" + $n2 + "'")
            $n++
            if ($n -ge 25) { break }
        }
    }
}
