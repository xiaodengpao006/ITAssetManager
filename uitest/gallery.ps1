$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$root = (Get-Location).Path
$shotsDir = Join-Path $root 'uitest/shots'
$files = @(Get-ChildItem -Path $shotsDir -Filter '*.png' -ErrorAction SilentlyContinue | Sort-Object Name)

$html = @"
<!DOCTYPE html>
<html lang="zh">
<head>
<meta charset="utf-8">
<title>UI Gallery</title>
<style>
  body { background:#1e293b; margin:0; padding:24px; font-family:"Microsoft YaHei UI",sans-serif; }
  h1 { color:#e2e8f0; font-size:18px; margin:0 0 16px; }
  .card { background:#0f172a; border-radius:10px; padding:14px; margin-bottom:22px; display:block; box-shadow:0 4px 14px rgba(0,0,0,.35); }
  .cap { color:#94a3b8; font-size:13px; margin-bottom:8px; }
  img { display:block; width:100%; border-radius:6px; }
</style>
</head>
<body>
<h1>ITAssetManager UI Screenshots</h1>
"@

foreach ($f in $files) {
    $src = [System.Drawing.Image]::FromFile($f.FullName)
    $maxW = 760
    $scale = [Math]::Min(1.0, $maxW / $src.Width)
    $w = [int]($src.Width * $scale)
    $h = [int]($src.Height * $scale)
    $bmp = New-Object System.Drawing.Bitmap($w, $h)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.DrawImage($src, 0, 0, $w, $h)
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Jpeg)
    $b64 = [System.Convert]::ToBase64String($ms.ToArray())
    $g.Dispose(); $bmp.Dispose(); $ms.Dispose(); $src.Dispose()
    $html += "<div class='card'><div class='cap'>$($f.Name)</div><img src='data:image/jpeg;base64,$b64'></div>`n"
}

$html += "</body></html>"
[System.IO.File]::WriteAllText((Join-Path $root 'uitest/ui_gallery.html'), $html, [System.Text.UTF8Encoding]::new($false))
Write-Output ("GALLERY: " + $files.Count + " images -> uitest/ui_gallery.html")
