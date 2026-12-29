$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc64 = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$csc32 = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe'
New-Item -ItemType Directory -Force -Path (Join-Path $root 'bin') | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $root 'logs') | Out-Null

# 运行期资源随构建同步到 bin；源 firmware 目录保持只读基准，不写入颜色补丁产物。
if (Test-Path (Join-Path $root 'firmware')) {
    Copy-Item -Path (Join-Path $root 'firmware') -Destination (Join-Path $root 'bin') -Recurse -Force
}
if (Test-Path (Join-Path $root 'macros')) {
    New-Item -ItemType Directory -Force -Path (Join-Path $root 'bin\macros') | Out-Null
    Copy-Item -Path (Join-Path $root 'macros\*') -Destination (Join-Path $root 'bin\macros') -Recurse -Force
}
if (Test-Path (Join-Path $root 'macro-device-map.ini')) {
    Copy-Item -Path (Join-Path $root 'macro-device-map.ini') -Destination (Join-Path $root 'bin\macro-device-map.ini') -Force
}

$allSources = Get-ChildItem -LiteralPath (Join-Path $root 'src') -Filter '*.cs' | ForEach-Object { $_.FullName }
$probeSources = $allSources | Where-Object { $_ -notmatch '\\(MainForm|Program|Theme|ThemeCatalog|LegacyTheme|Glass|PixelDialogs|MacroEventDialog|CpiColorDialog|MouseMapPanel|TickSlider|FirmwareFlasher|DfuWorker)\.cs$' }
$guiSources = $allSources | Where-Object { $_ -notmatch '\\(Probe|DfuWorker)\.cs$' }
$workerSources = @(
    (Join-Path $root 'src\DfuWorker.cs'),
    (Join-Path $root 'src\CpiColorFirmware.cs'),
    (Join-Path $root 'src\Hid.cs')
)
$resources = @(
    "/resource:$(Join-Path $root 'assets\m42-top.png'),M42Top.png",
    "/resource:$(Join-Path $root 'assets\xtrfy-logo.png'),XtrfyLogo.png",
    "/resource:$(Join-Path $root 'assets\switch-off.png'),SwitchOff.png",
    "/resource:$(Join-Path $root 'assets\switch-on.png'),SwitchOn.png"
)

& $csc64 /nologo /codepage:65001 /target:exe /platform:anycpu `
    /out:"$(Join-Path $root 'bin\m42probe.exe')" `
    $probeSources
if ($LASTEXITCODE -ne 0) { throw "m42probe 编译失败：$LASTEXITCODE" }

# 原厂 ota_usb_boot.dll 是 32 位，刷写辅助进程必须固定 x86。
& $csc32 /nologo /codepage:65001 /target:exe /platform:x86 `
    /out:"$(Join-Path $root 'bin\M42DfuWorker.exe')" `
    $workerSources
if ($LASTEXITCODE -ne 0) { throw "M42DfuWorker 编译失败：$LASTEXITCODE" }

& $csc64 /nologo /codepage:65001 /target:winexe /platform:anycpu `
    /win32icon:"$(Join-Path $root 'assets\M42Control.ico')" `
    $resources `
    /out:"$(Join-Path $root 'bin\M42 Controller V2.3.4.exe')" `
    $guiSources

if ($LASTEXITCODE -ne 0) { throw "主程序编译失败：$LASTEXITCODE" }
Write-Host "BUILD OK: $(Join-Path $root 'bin\M42 Controller V2.3.4.exe')"
Write-Host "WORKER OK: $(Join-Path $root 'bin\M42DfuWorker.exe')"
