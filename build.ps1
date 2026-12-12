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
DesktopSnow — зимний снег, гирлянда и интерактивный снеговик для Windows
==========================================================================

Как запустить:
1. Перенесите DesktopSnow.exe в постоянную папку (например, в «Загрузки» или Documents) и запустите двойным кликом.
   Установка и сторонние программы не требуются — всё в одном файле.
2. Если Windows SmartScreen покажет предупреждение («Система Windows защитила ваш компьютер»):
   нажмите «Подробнее» -> «Выполнить в любом случае» (файл без платной цифровой подписи).

Управление:
- При запуске сразу открывается окно настроек, а в области уведомлений («Скрытые значки» ^ возле часов) появляется значок снежинки.
- Когда вы закрываете окно настроек, снег и гирлянда продолжают работать в фоне, а панель настроек можно вернуть двойным кликом по значку снежинки или повторным запуском файла.
- При первом запуске из постоянной папки автоматически включается фоновый автозапуск с Windows — значок сразу будет появляться в скрытых значках после входа в систему (отключить можно через меню значка в трее).
- Все настройки применяются сразу без перезапуска; чтобы завершить работу программы, выберите «Выход» в меню значка или нажмите «Выйти из программы» внизу окна настроек.
"@
[System.IO.File]::WriteAllText((Join-Path $stageDir "Прочти меня.txt"), $guideText, [System.Text.Encoding]::UTF8)

$zipPath = Join-Path $distDir "DesktopSnow-Windows.zip"
if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
Compress-Archive -Path (Join-Path $stageDir "*") -DestinationPath $zipPath -CompressionLevel NoCompression
Remove-Item $stageDir -Recurse -Force

Write-Host "Built: $outExe"
Write-Host "Dist EXE: $distExe"
Write-Host "Dist ZIP: $zipPath"
