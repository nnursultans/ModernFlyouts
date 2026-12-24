## Summary
Describe the changes made in this Pull Request and the motivation behind them.

## Related Issues
Closes #

## Security & Compatibility Checklist
- [ ] Clean Release build passes with `.NET Framework 4.8` `MSBuild.exe` (strict **C# 5** compatibility in `ModernFlyouts.csproj` and `Installer`)
- [ ] Full unit test suite (`dotnet test Tests/SwiftFlyouts.Tests/SwiftFlyouts.Tests.csproj -c Release`) passes with zero failures
- [ ] New or updated unit tests added for logic, security, or bug fixes
- [ ] No passwords, OAuth tokens, API keys, client secrets, or personal data included
- [ ] Backward compatibility with existing `settings.xml` and `.mflyout` presets preserved
- [ ] Documentation (`README.md`, `PRIVACY.md`, `SECURITY.md`, `CHANGELOG.md`, `docs/ARCHITECTURE.md`) updated if behavior changed
