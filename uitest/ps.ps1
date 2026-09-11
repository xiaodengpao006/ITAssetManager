Get-Process ITAssetManager -ErrorAction SilentlyContinue | ForEach-Object { Write-Output ("PID=" + $_.Id + " title=" + $_.MainWindowTitle) }
