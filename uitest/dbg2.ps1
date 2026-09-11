Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
function Get-MainWindow($proc) {
    $root = [System.Windows.Automation.AutomationElement]::RootElement
    $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $proc.Id)
    Write-Output ("probe pid=" + $proc.Id)
    $ws = $root.FindAll([System.Windows.Automation.TreeScope]::Children, $cond)
    Write-Output ("found windows=" + $ws.Count)
    foreach ($w in $ws) {
        Write-Output ("  candidate name len=" + $w.Current.Name.Length + " matches=" + ($w.Current.Name -like "BGX IT*"))
        if ($w.Current.Name -like "BGX IT*") { return $w }
    }
    return $null
}
$proc = Get-Process ITAssetManager -ErrorAction SilentlyContinue | Select-Object -First 1
$main = Get-MainWindow $proc
Write-Output ("main=" + $main)
