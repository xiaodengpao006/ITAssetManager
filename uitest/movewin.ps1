param([int]$X = 1500, [int]$Y = 900)
Add-Type @"
using System;
using System.Runtime.InteropServices;
public class W {
    [DllImport("user32.dll")]
    public static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int cx, int cy, uint f);
}
"@
$p = Get-Process ITAssetManager -ErrorAction SilentlyContinue | Select-Object -First 1
if ($p) {
    [W]::SetWindowPos($p.MainWindowHandle, [IntPtr]::Zero, $X, $Y, 0, 0, 0x0001 -bor 0x0004) | Out-Null
    Write-Output ("MOVED to " + $X + "," + $Y)
} else {
    Write-Output "NOPROC"
}
