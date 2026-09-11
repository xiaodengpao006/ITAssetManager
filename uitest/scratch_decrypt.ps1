$ErrorActionPreference = 'Stop'
$root = (Get-Location).Path
$binDir = Join-Path $root 'ITAssetManager/bin/Debug/net10.0-windows'
[System.IO.Directory]::SetCurrentDirectory($binDir)
Add-Type -Path (Join-Path $binDir 'ITAssetManager.dll')
$plain = [ITAssetManager.CryptoHelper]::Decrypt('KZD/ZHPMON41prv2mvFFJi829QWSv6QlIJzzjCMTEJ7RLMAH+X20j5K/Lpouuck2SxiPzQyPkQJOLdcBSbDcs4zUnbp0Nmqy2hbU6vMoWgzhF8AzhOURECII7GyHY+F3fwEtmrFEeP8jXbxwksbLxw==')
Write-Output ("PLAIN: " + $plain)
