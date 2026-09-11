$ErrorActionPreference = 'Continue'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
$base = 'C:\Users\XIAOXI~1\AppData\Local\Temp\probe'
try { [Reflection.Assembly]::LoadFrom("$base\SunnyUI.Common.dll") | Out-Null } catch { "Common load err: $($_.Exception.Message)" }
try { [Reflection.Assembly]::LoadFrom("$base\SunnyUI.dll") | Out-Null } catch { "Sunny load err: $($_.Exception.Message)" }
$asm = [AppDomain]::CurrentDomain.GetAssemblies() | Where-Object { $_.GetName().Name -eq 'SunnyUI' } | Select-Object -First 1
if (-not $asm) { "SunnyUI assembly NOT loaded"; exit }
$types = @()
try { $types = $asm.GetTypes() } catch [Reflection.ReflectionTypeLoadException] { $types = $_.Exception.Types | Where-Object { $_ } }
"Loaded types: $($types.Count)"
"---UIForm props---"
$uiForm = $types | Where-Object { $_.FullName -eq 'Sunny.UI.UIForm' }
if ($uiForm) { $uiForm.GetProperties() | Where-Object { $_.Name -match 'Title|Style|Color|Rect' } | ForEach-Object { "$($_.Name):$($_.PropertyType.Name)" } }
"---UIStyle---"
$style = $types | Where-Object { $_.FullName -eq 'Sunny.UI.UIStyle' }
if ($style) { [Enum]::GetNames($style) }
"---UIScrollBar props---"
$sb = $types | Where-Object { $_.FullName -eq 'Sunny.UI.UIScrollBar' }
if ($sb) { $sb.GetProperties() | Where-Object { $_.Name -match 'Color|Style|Back' } | ForEach-Object { "$($_.Name):$($_.PropertyType.Name)" } }
"---DONE---"
