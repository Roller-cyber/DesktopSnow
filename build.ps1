$ErrorActionPreference = "Stop"

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "csc.exe not found at $csc"
}

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$outDir = Join-Path $root "bin"
$distDir = Join-Path $root "dist"
$icoPath = Join-Path $root "assets\DesktopSnow.ico"
$manifestPath = Join-Path $root "app.manifest"

if (-not (Test-Path $outDir)) { New-Item -ItemType Directory -Path $outDir | Out-Null }
if (-not (Test-Path $distDir)) { New-Item -ItemType Directory -Path $distDir | Out-Null }

$outExe = Join-Path $outDir "DesktopSnow.exe"
$sources = Get-ChildItem (Join-Path $root "src\*.cs") | ForEach-Object { $_.FullName }

$argsList = @(
    "/nologo",
    "/utf8output",
    "/codepage:65001",
    "/target:winexe",
    "/platform:anycpu",
    "/optimize+",
    "/unsafe+",
    "/out:$outExe",
    "/reference:System.dll",
    "/reference:System.Drawing.dll",
    "/reference:System.Windows.Forms.dll"
)
if (Test-Path $icoPath) {
    $argsList += "/win32icon:$icoPath"
}
if (Test-Path $manifestPath) {
    $argsList += "/win32manifest:$manifestPath"
}
$argsList += $sources

& $csc @argsList
if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}

# Create ready-to-send distribution artifacts in dist\
$distExe = Join-Path $distDir "DesktopSnow.exe"
Copy-Item -Path $outExe -Destination $distExe -Force

$stageDir = Join-Path $distDir "_stage"
if (Test-Path $stageDir) { Remove-Item $stageDir -Recurse -Force }
New-Item -ItemType Directory -Path $stageDir | Out-Null

Copy-Item -Path $outExe -Destination (Join-Path $stageDir "DesktopSnow.exe") -Force

$guideText = @"
DesktopSnow — зимний снег и случайный снеговик для Windows
===========================================================

Как запустить:
1. Просто запусти DesktopSnow.exe двойным кликом.
   Никакой установки и сторонних программ не нужно — всё в одном файле.
2. Если Windows SmartScreen покажет предупреждение («Система Windows защитила ваш компьютер»):
   нажми «Подробнее» -> «Выполнить в любом случае» (файл без цифровой подписи, поэтому Windows спрашивает при скачивании из интернета).

Управление:
- Чтобы открыть настройки, просто ещё раз запусти DesktopSnow.exe или нажми правой/двойным кликом на значок снежинки в системном трее (возле часов, возможно под стрелочкой ^).
- Все настройки (FPS, размер и количество снежинок, порывы ветра, бюджет памяти, цвет цилиндра и шарфа снеговика) применяются мгновенно.
- Когда в случайный момент появится снеговик — нажми на него мышкой, чтобы он развалился!
- Выйти из программы можно через меню в трее («Выход») или красную кнопку «Выйти из программы» внизу окна настроек.
- В трее также можно включить «Автозапуск с Windows».
"@
[System.IO.File]::WriteAllText((Join-Path $stageDir "Прочти меня.txt"), $guideText, [System.Text.Encoding]::UTF8)

$zipPath = Join-Path $distDir "DesktopSnow-Windows.zip"
if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
Compress-Archive -Path (Join-Path $stageDir "*") -DestinationPath $zipPath -CompressionLevel NoCompression
Remove-Item $stageDir -Recurse -Force

Write-Host "Built: $outExe"
Write-Host "Dist EXE: $distExe"
Write-Host "Dist ZIP: $zipPath"
