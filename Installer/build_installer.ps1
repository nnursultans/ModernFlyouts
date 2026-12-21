$ErrorActionPreference = "Stop"

$projectRoot = Split-Path -Parent $PSScriptRoot
$fwDir = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$wpfDir = "$fwDir\WPF"
$csc = "$fwDir\csc.exe"

# 1. Generate Icon & Build SwiftFlyouts.exe
powershell -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot "generate_icon.ps1")
if ($LASTEXITCODE -ne 0) { throw "Icon generation failed" }
powershell -ExecutionPolicy Bypass -File (Join-Path $projectRoot "build.ps1")
if ($LASTEXITCODE -ne 0) { throw "SwiftFlyouts build failed" }

$iconFile = Join-Path $projectRoot "ModernFlyouts.ico"
$manifestFile = Join-Path $PSScriptRoot "installer.manifest"
if (!(Test-Path $manifestFile)) { $manifestFile = Join-Path $projectRoot "app.manifest" }
$appExe = Join-Path $projectRoot "bin\Release\SwiftFlyouts.exe"

$stagingDir = Join-Path $PSScriptRoot "obj"
$distDir = Join-Path $projectRoot "dist"
if (!(Test-Path $stagingDir)) { New-Item -ItemType Directory -Path $stagingDir | Out-Null }
if (!(Test-Path $distDir)) { New-Item -ItemType Directory -Path $distDir | Out-Null }

# 2. Compile Uninstall.exe
$uninstallSrc = Join-Path $PSScriptRoot "UninstallerProgram.cs"
$uninstallExe = Join-Path $stagingDir "Uninstall.exe"

Write-Host "Compiling Uninstall.exe..." -ForegroundColor Cyan
& $csc /nologo /target:winexe /optimize+ /platform:x64 /codepage:65001 `
    "/out:$uninstallExe" `
    "/win32icon:$iconFile" `
    "/win32manifest:$manifestFile" `
    "/r:$wpfDir\WindowsBase.dll" `
    "/r:$wpfDir\PresentationCore.dll" `
    "/r:$wpfDir\PresentationFramework.dll" `
    "/r:$fwDir\System.Xaml.dll" `
    "/r:$fwDir\System.Core.dll" `
    $uninstallSrc

if ($LASTEXITCODE -ne 0) { throw "Failed to compile Uninstall.exe" }

# 3. GZip-compress payload files for embedded single-file installer
function Compress-Payload([string]$srcPath, [string]$gzPath) {
    $bytes = [System.IO.File]::ReadAllBytes($srcPath)
    $fs = [System.IO.File]::Create($gzPath)
    $gz = New-Object System.IO.Compression.GZipStream($fs, [System.IO.Compression.CompressionLevel]::Optimal)
    $gz.Write($bytes, 0, $bytes.Length)
    $gz.Dispose()
    $fs.Dispose()
}

$appGz = Join-Path $stagingDir "SwiftFlyouts.exe.gz"
$uninstGz = Join-Path $stagingDir "Uninstall.exe.gz"
$icoGz = Join-Path $stagingDir "SwiftFlyouts.ico.gz"

Compress-Payload $appExe $appGz
Compress-Payload $uninstallExe $uninstGz
Compress-Payload $iconFile $icoGz

# 4. Compile single-file SwiftFlyouts_Setup.exe (modular Fluent Wizard: Engine + Ui + Xaml)
$engineSrc = Join-Path $PSScriptRoot "Setup.Engine.cs"
$uiSrc = Join-Path $PSScriptRoot "Setup.Ui.cs"
$xamlSrc = Join-Path $PSScriptRoot "Setup.Xaml.cs"
$setupOut = Join-Path $distDir "SwiftFlyouts_Setup.exe"

Write-Host "Packaging single-file installer SwiftFlyouts_Setup.exe..." -ForegroundColor Cyan
& $csc /nologo /target:winexe /optimize+ /platform:x64 /codepage:65001 `
    "/out:$setupOut" `
    "/win32icon:$iconFile" `
    "/win32manifest:$manifestFile" `
    "/r:$wpfDir\WindowsBase.dll" `
    "/r:$wpfDir\PresentationCore.dll" `
    "/r:$wpfDir\PresentationFramework.dll" `
    "/r:$fwDir\System.Xaml.dll" `
    "/r:$fwDir\System.Core.dll" `
    "/r:$fwDir\System.Drawing.dll" `
    "/r:$fwDir\System.Windows.Forms.dll" `
    "/res:$appGz,payload.SwiftFlyouts.exe.gz" `
    "/res:$uninstGz,payload.Uninstall.exe.gz" `
    "/res:$icoGz,payload.SwiftFlyouts.ico.gz" `
    $engineSrc $uiSrc $xamlSrc

if ($LASTEXITCODE -ne 0) { throw "Failed to compile SwiftFlyouts_Setup.exe" }

$sizeKb = [Math]::Round((Get-Item $setupOut).Length / 1KB, 1)
Write-Host "Installer successfully created: $setupOut ($sizeKb KB)" -ForegroundColor Green
