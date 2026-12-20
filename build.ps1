$ErrorActionPreference = "Stop"
Get-Process SwiftFlyouts,ModernFlyouts -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
$msbuild = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe"
$proj = Join-Path $PSScriptRoot "ModernFlyouts.csproj"

Write-Host "Building SwiftFlyouts (Release|x64)..." -ForegroundColor Cyan
& $msbuild $proj /p:Configuration=Release /p:Platform=x64 /v:minimal

if ($LASTEXITCODE -eq 0) {
    $exe = Join-Path $PSScriptRoot "bin\Release\SwiftFlyouts.exe"
    Write-Host "Build succeeded: $exe" -ForegroundColor Green
} else {
    Write-Error "Build failed with exit code $LASTEXITCODE"
}
