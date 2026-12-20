param(
    [string]$PackageName = "Nurik228.SwiftFlyouts",
    [string]$DisplayName = "SwiftFlyouts",
    [string]$Publisher = "CN=7D3BB1CA-4359-4AA0-AFE8-846B00E80C42",
    [string]$PublisherDisplayName = "Nurik228",
    [string]$Version = "",
    [switch]$Sign
)

$ErrorActionPreference = "Stop"

$msixDir = $PSScriptRoot
$projectRoot = Split-Path -Parent (Split-Path -Parent $msixDir)

# 1. Resolve version from Properties\AssemblyInfo.cs if not specified
if ([string]::IsNullOrWhiteSpace($Version)) {
    $asmInfo = Get-Content (Join-Path $projectRoot "Properties\AssemblyInfo.cs") -Raw
    if ($asmInfo -match 'AssemblyVersion\("([0-9]+\.[0-9]+\.[0-9]+\.[0-9]+)"\)') {
        $Version = $Matches[1]
    } else {
        $Version = "1.4.1.0"
    }
}

# 2. Build Release ModernFlyouts.exe
powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $projectRoot "Installer\generate_icon.ps1")
if ($LASTEXITCODE -ne 0) { throw "Icon generation failed" }

powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $projectRoot "build.ps1")
if ($LASTEXITCODE -ne 0) { throw "ModernFlyouts build failed" }

# 3. Locate MakeAppx.exe from Windows 10/11 SDK
$makeAppx = (Get-Command "makeappx.exe" -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source)
if (-not $makeAppx) {
    $sdkBinRoot = "${env:ProgramFiles(x86)}\Windows Kits\10\bin"
    if (Test-Path $sdkBinRoot) {
        $makeAppx = Get-ChildItem $sdkBinRoot -Filter "makeappx.exe" -Recurse -ErrorAction SilentlyContinue |
            Where-Object { $_.FullName -match "\\x64\\" } |
            Sort-Object FullName -Descending |
            Select-Object -First 1 -ExpandProperty FullName
    }
}
if (-not $makeAppx) {
    throw "MakeAppx.exe not found. Install Windows 10/11 SDK (winget install Microsoft.WindowsSDK.10.0.22621) or run the GitHub Actions 'Build MSIX' workflow."
}
Write-Host "Using MakeAppx: $makeAppx" -ForegroundColor Cyan

# 4. Stage MSIX layout
$stagingDir = Join-Path $msixDir "obj\stage"
if (Test-Path $stagingDir) { Remove-Item -Recurse -Force $stagingDir }
New-Item -ItemType Directory -Path $stagingDir -Force | Out-Null

$assetsDir = Join-Path $stagingDir "Assets"
powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $msixDir "generate_msix_assets.ps1") -OutputDir $assetsDir
if ($LASTEXITCODE -ne 0) { throw "MSIX asset generation failed" }

Copy-Item (Join-Path $projectRoot "bin\Release\ModernFlyouts.exe") -Destination (Join-Path $stagingDir "ModernFlyouts.exe")
Copy-Item (Join-Path $projectRoot "ModernFlyouts.ico") -Destination (Join-Path $stagingDir "ModernFlyouts.ico")

$manifestTemplate = Get-Content (Join-Path $msixDir "AppxManifest.xml") -Raw -Encoding UTF8
$manifestContent = $manifestTemplate `
    -replace '__PACKAGE_NAME__', $PackageName `
    -replace '__DISPLAY_NAME__', $DisplayName `
    -replace '__PUBLISHER__', $Publisher `
    -replace '__PUBLISHER_DISPLAY_NAME__', $PublisherDisplayName `
    -replace '__VERSION__', $Version

[System.IO.File]::WriteAllText((Join-Path $stagingDir "AppxManifest.xml"), $manifestContent, [System.Text.UTF8Encoding]::new($false))

# 5. Pack MSIX
$distDir = Join-Path $projectRoot "dist"
if (-not (Test-Path $distDir)) { New-Item -ItemType Directory -Path $distDir -Force | Out-Null }

$msixOut = Join-Path $distDir ("SwiftFlyouts_{0}_x64.msix" -f $Version)
if (Test-Path $msixOut) { Remove-Item -Force $msixOut }

Write-Host "Packing MSIX package: $msixOut" -ForegroundColor Cyan
& $makeAppx pack /o /d $stagingDir /p $msixOut
if ($LASTEXITCODE -ne 0) { throw "MakeAppx pack failed with exit code $LASTEXITCODE" }

# 6. Optional local self-signing (for sideload testing only; Microsoft Store accepts unsigned or Store-matched MSIX)
if ($Sign) {
    $signTool = Join-Path (Split-Path $makeAppx -Parent) "signtool.exe"
    if (-not (Test-Path $signTool)) {
        throw "SignTool.exe not found next to MakeAppx.exe"
    }
    $cert = Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert |
        Where-Object { $_.Subject -eq $Publisher } |
        Sort-Object NotAfter -Descending |
        Select-Object -First 1
    if (-not $cert) {
        Write-Host "Creating local self-signed code signing certificate for $Publisher..." -ForegroundColor Yellow
        $cert = New-SelfSignedCertificate -Type Custom -Subject $Publisher -KeyUsage DigitalSignature -FriendlyName "ModernFlyouts Local MSIX Dev Cert" -CertStoreLocation "Cert:\CurrentUser\My" -TextExtension @("2.5.29.37={text}1.3.6.1.5.5.7.3.3", "2.5.29.19={text}")
    }
    & $signTool sign /fd SHA256 /sha1 $cert.Thumbprint $msixOut
    if ($LASTEXITCODE -ne 0) { throw "SignTool failed with exit code $LASTEXITCODE" }
    Write-Host "Signed MSIX with local dev certificate ($($cert.Thumbprint))" -ForegroundColor Green
}

$sizeKb = [Math]::Round((Get-Item $msixOut).Length / 1KB, 1)
Write-Host "MSIX successfully created: $msixOut ($sizeKb KB)" -ForegroundColor Green
