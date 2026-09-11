$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type @"
using System;
using System.Runtime.InteropServices;
public class Win32S {
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    public struct RECT { public int Left, Top, Right, Bottom; }
}
"@
$proc = Get-Process ITAssetManager.Wpf -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $proc) { Write-Output 'APP_NOT_RUNNING'; exit 1 }
$h = $proc.MainWindowHandle
[Win32S]::SetWindowPos($h, [IntPtr]::Zero, 60, 60, 0, 0, 0x0005) | Out-Null
[Win32S]::SetForegroundWindow($h) | Out-Null
Start-Sleep -Milliseconds 800
$r = New-Object Win32S+RECT
[Win32S]::GetWindowRect($h, [ref]$r) | Out-Null
$left = [int]$r.Left; $top = [int]$r.Top; $right = [int]$r.Right; $bottom = [int]$r.Bottom
Write-Output ("RECT: " + $left + "," + $top + " -> " + $right + "," + $bottom)
if ($right -le $left -or $bottom -le $top) { Write-Output 'EMPTY_RECT'; exit 2 }
$bmp = New-Object System.Drawing.Bitmap(($right - $left), ($bottom - $top))
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.CopyFromScreen($left, $top, 0, 0, $bmp.Size)
$tmp = Join-Path $env:TEMP 'release_login_verify.png'
$bmp.Save($tmp, [System.Drawing.Imaging.ImageFormat]::Png)
$out = 'e:\ITAssetManager 修炼版\uitest\shots\release_login_verify.png'
Copy-Item $tmp $out -Force
$g.Dispose()
$bmp.Dispose()
Write-Output ("SAVED: " + $out)
