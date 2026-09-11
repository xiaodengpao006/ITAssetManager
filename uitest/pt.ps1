$p = Get-Process ITAssetManager -ErrorAction SilentlyContinue | Select-Object -First 1
Write-Output ("StartTime=" + $p.StartTime)
Write-Output ("Path=" + $p.Path)
