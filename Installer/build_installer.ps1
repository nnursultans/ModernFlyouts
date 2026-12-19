$ErrorActionPreference = "Stop"

$projectRoot = Split-Path -Parent $PSScriptRoot
$fwDir = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$wpfDir = "$fwDir\WPF"
$csc = "$fwDir\csc.exe"

# 1. Generate Icon & Build ModernFlyouts.exe
powershell -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot "generate_icon.ps1")
if ($LASTEXITCODE -ne 0) { throw "Icon generation failed" }
powershell -ExecutionPolicy Bypass -File (Join-Path $projectRoot "build.ps1")
if ($LASTEXITCODE -ne 0) { throw "ModernFlyouts build failed" }

$iconFile = Join-Path $projectRoot "ModernFlyouts.ico"
$manifestFile = Join-Path $projectRoot "app.manifest"
$appExe = Join-Path $projectRoot "bin\Release\ModernFlyouts.exe"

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

$appGz = Join-Path $stagingDir "ModernFlyouts.exe.gz"
$uninstGz = Join-Path $stagingDir "Uninstall.exe.gz"
$icoGz = Join-Path $stagingDir "ModernFlyouts.ico.gz"

Compress-Payload $appExe $appGz
Compress-Payload $uninstallExe $uninstGz
Compress-Payload $iconFile $icoGz

# 4. Compile single-file ModernFlyouts_Setup.exe
$setupSrc = Join-Path $PSScriptRoot "SetupWizardProgram.cs"
$setupOut = Join-Path $distDir "ModernFlyouts_Setup.exe"

Write-Host "Packaging single-file installer ModernFlyouts_Setup.exe..." -ForegroundColor Cyan
& $csc /nologo /target:winexe /optimize+ /platform:x64 /codepage:65001 `
    "/out:$setupOut" `
    "/win32icon:$iconFile" `
    "/win32manifest:$manifestFile" `
    "/r:$wpfDir\WindowsBase.dll" `
    "/r:$wpfDir\PresentationCore.dll" `
    "/r:$wpfDir\PresentationFramework.dll" `
    "/r:$fwDir\System.Xaml.dll" `
    "/r:$fwDir\System.Windows.Forms.dll" `
    "/res:$appGz,Payload.ModernFlyouts.exe.gz" `
    "/res:$uninstGz,Payload.Uninstall.exe.gz" `
    "/res:$icoGz,Payload.ModernFlyouts.ico.gz" `
    $setupSrc

if ($LASTEXITCODE -ne 0) { throw "Failed to compile ModernFlyouts_Setup.exe" }

$sizeKb = [Math]::Round((Get-Item $setupOut).Length / 1KB, 1)
Write-Host "Installer successfully created: $setupOut ($sizeKb KB)" -ForegroundColor Green
