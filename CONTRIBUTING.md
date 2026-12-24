# Contributing to SwiftFlyouts

Thank you for your interest in contributing to **SwiftFlyouts**!

## Development Requirements

- **OS:** Windows 10 (1903+) or Windows 11
- **.NET Framework 4.8** (built-in on Windows 10/11 — provides `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe`)
- **.NET SDK 8.0+** (for running the xUnit test suite via `dotnet test`)

## Important Language Compatibility Rule

`ModernFlyouts.csproj` and `Installer\SwiftFlyoutsInstaller.csproj` are compiled using the built-in .NET Framework 4.8 C# compiler (`csc.exe` / **C# 5**).  
Do **not** use C# 6+ syntax in those two projects (no `?.`, `$""` string interpolation, `nameof`, `out var`, `using var`, expression-bodied members, or `await` inside `catch`).  
The test project (`Tests\SwiftFlyouts.Tests`) uses modern SDK-style C# targeting `net48`.

## Building Locally (Release)

```powershell
# 1. Clean Release build of SwiftFlyouts (.NET Framework 4.8)
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe" ModernFlyouts.csproj /p:Configuration=Release /t:Rebuild /v:minimal

# 2. Build single-file Windows Setup Installer (optional)
powershell -NoProfile -ExecutionPolicy Bypass -File Installer\build_installer.ps1
```

## Running Automated Tests

```powershell
dotnet test Tests\SwiftFlyouts.Tests\SwiftFlyouts.Tests.csproj -c Release
```

## Running CI Checks Locally

Before opening a Pull Request, you can run the exact same checks as `.github/workflows/ci.yml`:

```powershell
# 1. Clean Release build + Installer
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe" ModernFlyouts.csproj /p:Configuration=Release /t:Rebuild /v:minimal
powershell -NoProfile -ExecutionPolicy Bypass -File Installer\build_installer.ps1

# 2. Full unit test suite
dotnet test Tests\SwiftFlyouts.Tests\SwiftFlyouts.Tests.csproj -c Release --verbosity normal

# 3. Formatting check (test project)
dotnet format whitespace Tests\SwiftFlyouts.Tests\SwiftFlyouts.Tests.csproj --verify-no-changes

# 4. Vulnerable NuGet packages check
dotnet list Tests\SwiftFlyouts.Tests\SwiftFlyouts.Tests.csproj package --vulnerable --include-transitive
```

## GitHub Actions Workflows

- **`.github/workflows/ci.yml`**: Runs on every `pull_request` and `push` to `main` (`windows-latest`, `permissions: contents: read`, `persist-credentials: false`). Verifies required files, clean Release build (`.NET 4.8` / C# 5), Setup Installer build, xUnit test suite, static security & Git hygiene checks, whitespace formatting, and NuGet vulnerability scan.
- **`.github/workflows/release.yml`**: Triggered on `v*.*.*` tags or `workflow_dispatch`. Builds Windows EXE + Installer + MSIX + iOS IPA, runs the full test suite, generates `SHA256SUMS.txt`, signs `SHA256SUMS.txt.sig` (when `RELEASE_MANIFEST_SIGNING_KEY_XML` is configured), signs Windows binaries (when Authenticode secrets are configured), and creates a **Draft Release** whenever signing secrets are not provisioned so unsigned production updates are never published automatically.
- **`.github/workflows/msix-build.yml`** & **`.github/workflows/ios-build.yml`**: Dedicated Microsoft Store MSIX and iOS `.ipa` builds.
- **`.github/dependabot.yml`**: Weekly automated dependency update PRs for `github-actions` and `nuget` (`/Tests/SwiftFlyouts.Tests`).

## Creating a New Release

1. Ensure `main` is green on `.github/workflows/ci.yml` and update `CHANGELOG.md`.
2. Tag the release commit (`git tag vX.Y.Z && git push origin vX.Y.Z`) or trigger `.github/workflows/release.yml` via `workflow_dispatch`.
3. Verify the workflow completes with all tests passing and `SHA256SUMS.txt` (+ `SHA256SUMS.txt.sig` when signing key is set) attached.
4. Review the **Draft Release** on GitHub, verify checksums/signatures on Windows 10/11, and publish manually after verification.

## Pull Request Guidelines

1. Keep changes focused and preserve backward compatibility with existing `settings.xml` and `.mflyout` presets.
2. Never commit API keys, OAuth client secrets, tokens, certificates, local `settings.xml`, or logs.
3. Add or update unit tests in `Tests\SwiftFlyouts.Tests` for any logic or security changes.
4. Ensure clean Release build (`MSBuild.exe`) and `dotnet test` pass with zero errors before opening a PR.
5. For security vulnerabilities, follow [SECURITY.md](SECURITY.md) instead of opening a public issue or PR.
