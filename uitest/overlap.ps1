# 解析 Designer.cs 控件边界并检测重叠
$ErrorActionPreference = 'Stop'
$dir = 'ITAssetManager/Views (视图层)'
$files = Get-ChildItem -Path $dir -Filter '*.Designer.cs' | Where-Object { $_.Name -match '^Form' }
$total = 0
foreach ($f in $files) {
    $text = Get-Content -Raw -Encoding UTF8 $f.FullName
    $controls = @{}
    # 提取每个控件的 Location 与 Size
    foreach ($m in [regex]::Matches($text, '([A-Za-z_][A-Za-z0-9_]*)\s*\.(Location|Size)\s*=\s*new\s+(?:System\.Drawing\.)?(?:Point|Size)\((\d+),\s*(\d+)\)')) {
        $name = $m.Groups[1].Value; $prop = $m.Groups[2].Value
        $v1 = [int]$m.Groups[3].Value; $v2 = [int]$m.Groups[4].Value
        if ($name -eq 'ClientSize' -or $name -eq 'MinimumSize' -or $name -eq 'MaximumSize') { continue }
        if (-not $controls.ContainsKey($name)) { $controls[$name] = @{ L = -1; T = -1; W = 0; H = 0 } }
        if ($prop -eq 'Location') { $controls[$name].L = $v1; $controls[$name].T = $v2 }
        else { $controls[$name].W = $v1; $controls[$name].H = $v2 }
    }
    $items = $controls.GetEnumerator() | Where-Object { $_.Value.L -ge 0 -and $_.Value.W -gt 0 } | ForEach-Object {
        [pscustomobject]@{ Name = $_.Key; L = $_.Value.L; T = $_.Value.T; R = $_.Value.L + $_.Value.W; B = $_.Value.T + $_.Value.H }
    }
    $list = @($items)
    for ($i = 0; $i -lt $list.Count; $i++) {
        for ($j = $i + 1; $j -lt $list.Count; $j++) {
            $a = $list[$i]; $b = $list[$j]
            $ox = [Math]::Min($a.R, $b.R) - [Math]::Max($a.L, $b.L)
            $oy = [Math]::Min($a.B, $b.B) - [Math]::Max($a.T, $b.T)
            if ($ox -gt 4 -and $oy -gt 4) {
                Write-Output ("{0}: {1} [{2},{3},{4},{5}] <-> {6} [{7},{8},{9},{10}] 重叠 {11}x{12}" -f $f.BaseName, $a.Name, $a.L, $a.T, $a.R, $a.B, $b.Name, $b.L, $b.T, $b.R, $b.B, $ox, $oy)
                $total++
            }
        }
    }
}
Write-Output ("=== 总重叠: {0} 处 ===" -f $total)
