# Privacy Policy — SwiftFlyouts

SwiftFlyouts is an open-source Windows utility with **zero telemetry, zero analytics, and zero ads**. Because the application includes optional cloud sync and background update checks, it is **not** strictly offline by default — below is the exact breakdown of what stays local and what is sent over the network.

## 1. Data That Stays Local

- **Application Settings:** Stored in `%APPDATA%\ModernFlyoutsClone\settings.xml` (with atomic backup `settings.xml.bak`) and optional local mirror `%LOCALAPPDATA%\SwiftFlyoutsSync\cloud_mirror.xml`.
- **OAuth Credentials (only if Google Sync is enabled):** Encrypted at rest using Windows **DPAPI** (`ProtectedData`, `DataProtectionScope.CurrentUser`) in `%LOCALAPPDATA%\SwiftFlyoutsSync\google_account.dat` and `google_client.dat`.
- **Keyboard & Foreground Window Inspection:**
  - Low-level keyboard hook (`WH_KEYBOARD_LL`) is used strictly in memory to detect volume, media, brightness, Lock/Insert, and hardware toggle keys. **No keystrokes are recorded, logged, or transmitted.**
  - Active window titles are inspected strictly in memory by `EyeCareModule` to adapt accent colors and toggle the warm reading overlay. Titles are never written to disk or sent over the network.

## 2. Requests Sent to GitHub

- **Automatic Update Checks** (`https://api.github.com/repos/nnursultans/ModernFlyouts/releases/latest` and fallback `HEAD https://github.com/nnursultans/ModernFlyouts/releases/latest`):
  - Active by default in standalone/installer builds (disabled automatically in Microsoft Store MSIX builds).
  - Runs 3 seconds after startup and every 4 hours while running.
  - Sends only standard HTTPS request headers (`User-Agent: SwiftFlyouts/<version>`). No hardware identifiers, user IDs, or personal data are sent.
- **Manual Update Downloads** (`https://github.com`, `https://objects.githubusercontent.com`, `https://release-assets.githubusercontent.com`):
  - Performed only when you click **Download & Install** in **Settings → About**.

## 3. Data Sent to Google (Opt-In Only)

- **Inactive by default:** Zero requests are sent to Google unless you explicitly enter your OAuth Desktop Client ID and sign in via **Settings → General & Preview → Google Account Settings Sync**.
- **Endpoints:** `https://accounts.google.com/o/oauth2/v2/auth`, `https://oauth2.googleapis.com/token`, `https://www.googleapis.com/oauth2/v3/userinfo`, `https://www.googleapis.com/drive/v3/files`, `https://www.googleapis.com/upload/drive/v3/files`.
- **Scope:** Restricted to `openid email https://www.googleapis.com/auth/drive.appdata`. SwiftFlyouts cannot view or access your personal Google Drive files — only its own hidden `appDataFolder`.
- **Uploaded payload:** Only `settings.xml` (theme, layout, module toggles).

## 4. Data Recorded in Diagnostic Logs

- Stored locally at `%APPDATA%\ModernFlyoutsClone\error.log` (rotated at 256 KB, up to 3 archives `error.log.1..3`).
- Logs record timestamps, severity levels (`INFO`, `WARNING`, `ERROR`, `CRITICAL`), operation context, exception types/stack traces, and HTTP status codes.
- `Logger.SanitizeMessage` automatically redacts `access_token`, `refresh_token`, `client_secret`, `Bearer`/`Authorization` headers, OAuth `code`, passwords, and email addresses before writing to disk. XML contents are not written to logs.
- Logs are **never** uploaded automatically.

## 5. How to Disable Network Features

- **Disable Automatic Update Checks:** Open **Settings → General & Preview → Automatic Update Checks** and toggle it **Off** (`AutoCheckUpdatesEnabled = false`). Manual checks in **Settings → About** remain available on demand.
- **Disable Google Sync:** Click **Sign Out** in **Settings → General & Preview → Google Account Settings Sync** (deletes local DPAPI token files immediately), or set `GoogleAutoSyncEnabled` to `false` in `settings.xml` to disable automatic uploads while keeping manual sync. You can also revoke permissions anytime at https://myaccount.google.com/permissions.

## 6. Contact

For privacy questions, open an issue at https://github.com/nnursultans/ModernFlyouts/issues.
