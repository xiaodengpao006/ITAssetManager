Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
$root = [System.Windows.Automation.AutomationElement]::RootElement
$cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty, 24900)
$ws = $root.FindAll([System.Windows.Automation.TreeScope]::Children, $cond)
Write-Output ("windows: " + $ws.Count)
foreach ($w in $ws) {
    Write-Output ("W: '" + $w.Current.Name + "' class=" + $w.Current.ClassName)
    $all = $w.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
    Write-Output ("   descendants: " + $all.Count)
    $n = 0
    foreach ($c in $all) {
        if ($c.Current.Name -and $c.Current.Name.Length -gt 1) {
            Write-Output ("   - " + $c.Current.Name)
            $n++
            if ($n -ge 15) { break }
        }
    }
}
