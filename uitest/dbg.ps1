Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
$p = Get-Process ITAssetManager -ErrorAction SilentlyContinue | Select-Object -First 1
$root = [System.Windows.Automation.AutomationElement]::RootElement
$cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $p.Id)
$ws = $root.FindAll([System.Windows.Automation.TreeScope]::Children, $cond)
Write-Output ("count=" + $ws.Count)
foreach ($w in $ws) {
    $n = $w.Current.Name
    Write-Output ("name=[" + $n + "] len=" + $n.Length + " class=" + $w.Current.ClassName)
    Write-Output ("  matches BGX IT: " + ($n -like "BGX IT*"))
}
