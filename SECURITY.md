# Security Policy

## Supported Versions

| Version | Supported |
| :--- | :---: |
| `1.7.x` | Yes |
| `< 1.7.0` | No (please upgrade) |

## Reporting a Vulnerability

**Please do not report security vulnerabilities through public GitHub issues.**

To report a security issue or critical vulnerability privately:
1. Open a private report via **GitHub Security Advisories**: https://github.com/nnursultans/ModernFlyouts/security/advisories/new
2. If GitHub Security Advisories are unavailable, open a minimal issue requesting a private contact channel without disclosing exploit details, proof-of-concept payloads, or sensitive data.

Please include:
- Affected SwiftFlyouts version and Windows build (`winver`).
- Minimal reproduction steps.
- Description of the potential security impact.

### How Reports Are Handled
- Reports are triaged by the maintainer to verify scope and severity.
- Fixes are developed and verified with automated regression tests before public disclosure.
- Because SwiftFlyouts is a community-maintained open-source project, response and remediation timelines depend on maintainer availability and issue complexity.

## Security Architecture & External Data Flow

- **External Services Contacted:**
  - **GitHub (`api.github.com`, `github.com`, `objects.githubusercontent.com`, `release-assets.githubusercontent.com`):** Used for update checks (standalone/installer builds; can be disabled in Settings → General & Preview → Automatic Update Checks) and user-initiated update downloads.
  - **Google (`accounts.google.com`, `oauth2.googleapis.com`, `www.googleapis.com`):** Opt-in only when the user explicitly configures an OAuth client and signs in for Google Drive `appDataFolder` settings backup.
- **Update Verification (`Core/UpdateChecker.cs`):**
  - Strictly enforces `HTTPS` (port 443) and validates every redirect hop against official GitHub hosts (blocking `HTTP`, IP literals, `localhost`, and untrusted domains).
  - Requires a cryptographically signed release manifest (`SHA256SUMS.txt` + `SHA256SUMS.txt.sig` verified via RSA-SHA256) and constant-time SHA-256 verification of the installer before execution, failing closed if verification fails or no signing key is configured.
  - Supports Win32 Authenticode (`WinVerifyTrust`) and publisher validation; tampered or mismatched signatures are always rejected.
- **OAuth Token Protection (`Core/GoogleAccountSync.cs`):**
  - Uses RFC 8252 loopback OAuth 2.0 (`HTTP GET` only, single-use callback, constant-time `state`, timeout) and RFC 7636 PKCE (`S256`).
  - Encrypts stored tokens at rest using Windows **DPAPI** (`ProtectedData` with `DataProtectionScope.CurrentUser`) and automatically clears revoked tokens on `invalid_grant`.
- **Configuration & Logging Security (`Core/AppSettings.cs`, `Core/Logger.cs`):**
  - XML configuration (`settings.xml`, `.mflyout`, local mirror) is parsed via `XmlReader` with `DtdProcessing.Prohibit`, `XmlResolver = null`, and a 256 KB hard size limit to block XXE and entity-expansion DoS attacks, with atomic saves (`settings.xml.bak`).
  - Diagnostic logs (`error.log`) automatically redact OAuth tokens, `Bearer`/`Authorization` headers, `client_secret`, authorization codes, passwords, and email addresses.
