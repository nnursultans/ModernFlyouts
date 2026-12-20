# Инструкция по публикации в Microsoft Store (MSIX и Win32 EXE)

Проект поддерживает **оба** официальных способа публикации в Microsoft Store:
- **Вариант A — MSIX (Desktop Bridge / `runFullTrust`)** — загрузка готового `.msix`-пакета прямо в Partner Center.
- **Вариант B — Win32 EXE (`/S`)** — ссылка на `ModernFlyouts_Setup.exe` из GitHub Releases.

---

## Вариант A: Публикация пакета MSIX

В папке `Packaging/MSIX/` подготовлен полный комплект:
- [AppxManifest.xml](Packaging/MSIX/AppxManifest.xml) — манифест с `runFullTrust`, протоколом `modernflyouts://`, ассоциацией `.mflyout` и системной задачей автозапуска `windows.startupTask`.
- [generate_msix_assets.ps1](Packaging/MSIX/generate_msix_assets.ps1) — автоматическая генерация всех обязательных PNG-плиток (`StoreLogo`, `44x44`, `71x71`, `150x150`, `310x150`, `310x310`).
- [build_msix.ps1](Packaging/MSIX/build_msix.ps1) — сборка `.msix` через `MakeAppx.exe` (плюс `-Sign` для локальной тестовой подписи).
- [.github/workflows/msix-build.yml](.github/workflows/msix-build.yml) — сборка готового `.msix` в облаке на `windows-latest` с вашими данными из Partner Center (Windows SDK на локальном ПК не нужен).

### Шаги для загрузки MSIX в Microsoft Partner Center
1. В [Microsoft Partner Center](https://partner.microsoft.com/dashboard) создайте продукт (**Apps and games → New product → MSIX or PWA app**) и зарезервируйте уникальное имя (имя `ModernFlyouts` уже занято).
2. Откройте **Product management → Product identity** и скопируйте 3 значения:
   - `Package/Identity/Name`
   - `Package/Identity/Publisher` (вида `CN=XXXXXXXX-XXXX-XXXX-XXXX-XXXXXXXXXXXX`)
   - `Package/Properties/PublisherDisplayName`
3. Соберите `.msix` с этими точными значениями любым из двух способов:
   - **Через GitHub Actions (проще всего):** откройте вкладку **Actions → Build Windows MSIX → Run workflow**, вставьте `package_name`, `display_name`, `publisher`, `publisher_display_name` и скачайте артефакт `ModernFlyouts-Windows-MSIX` (`ModernFlyouts_1.4.1.0_x64.msix`).
   - **Локально (если установлен Windows 10/11 SDK):**
     ```powershell
     powershell -ExecutionPolicy Bypass -File Packaging\MSIX\build_msix.ps1 `
       -PackageName "<Package/Identity/Name>" `
       -DisplayName "<Зарезервированное имя>" `
       -Publisher "<Package/Identity/Publisher>" `
       -PublisherDisplayName "<PublisherDisplayName>"
     ```
4. Загрузите полученный `.msix` в разделе **Packages** вашей заявки Partner Center (подписывать файл для Store **не нужно** — Microsoft подписывает MSIX своим сертификатом при публикации).
5. В разделе **Properties / Store listings** укажите политику конфиденциальности:
   ```text
   https://github.com/nnursultans/ModernFlyouts/blob/main/PRIVACY.md
   ```
6. В **Notes for certification** обязательно укажите обоснование для `runFullTrust` (текст ниже в Шаге 4).

---

## Вариант B: Публикация Win32 EXE (`/S`)

Классический `.exe`-установщик хостится напрямую на GitHub Releases.

### Что уже готово в проекте
- **Тихая установка (silent install):** `ModernFlyouts_Setup.exe /S` (также поддерживаются `/SILENT`, `/VERYSILENT`, `/Q`, `--silent`, `/D=<путь>`). Устанавливает приложение без окон, не создаёт лишний ярлык на Рабочем столе по умолчанию, не открывает UI при установке, возвращает код `0` при успехе и `1` при ошибке.
- **Тихое удаление (silent uninstall):** `Uninstall.exe /S` прописан в `HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\ModernFlyouts\QuietUninstallString` (для Microsoft Store и `winget`).
- **Политика конфиденциальности:** [PRIVACY.md](PRIVACY.md) (`https://github.com/nnursultans/ModernFlyouts/blob/main/PRIVACY.md`).

---

## Пошаговая подача в Microsoft Partner Center

### Шаг 1. Регистрация и резервирование имени
1. Перейдите в [Microsoft Partner Center](https://partner.microsoft.com/dashboard) и войдите под своей учётной записью Microsoft.
2. Завершите регистрацию разработчика Windows (физлицо).
3. В разделе **Apps and games → New product → MSI or EXE app** зарезервируйте **уникальное имя** приложения.
   > **Важно:** имя `ModernFlyouts` в Microsoft Store уже занято (ModernFlyouts-Community), поэтому выберите своё уникальное имя (например, `FluentOSD` или `ModernFlyouts Fluent`).

### Шаг 2. Заполнение параметров пакета (Packages)
В разделе **Packages** укажите:
- **Package URL:** прямая HTTPS-ссылка на файл установщика из последнего релиза GitHub:
  ```text
  https://github.com/nnursultans/ModernFlyouts/releases/download/v1.4.1/ModernFlyouts_Setup.exe
  ```
- **Architecture:** `x64`
- **Language:** `Russian`, `English` (и при желании остальные 7 языков)
- **Installer parameters (Silent switch):**
  ```text
  /S
  ```
- **Minimum Windows version:** Windows 10 (build 17763 / 1809 или выше)

### Шаг 3. Свойства, возрастной рейтинг и приватность
- **Privacy policy URL:**
  ```text
  https://github.com/nnursultans/ModernFlyouts/blob/main/PRIVACY.md
  ```
- **Category:** Utilities & tools (Утилиты и средства)
- **Age ratings (IARC):** пройдите короткую анкету (получится рейтинг `3+` / `E`).
- **Store listings:** добавьте описание (EN / RU), иконку (`ModernFlyouts.ico`, экспортированную в PNG 300×300) и 2–4 скриншота всплывающей панели и окна настроек.

### Шаг 4. Пояснение для модераторов (Notes for certification)
В поле **Notes for certification** вставьте краткое пояснение, чтобы ускорить проверку:
```text
This is a lightweight Windows OSD utility that displays Fluent Design flyouts for volume, media playback (SMTC), display brightness, airplane mode, and lock keys.
- Silent install switch: /S (installs per-user to %LocalAppData%\Programs\ModernFlyouts, exit code 0 on success).
- Silent uninstall switch: /S (registered in QuietUninstallString).
- Uses standard Win32 low-level keyboard hook (WH_KEYBOARD_LL) and Core Audio / WMI APIs locally to detect hardware volume, brightness, and lock key changes. No keystrokes are logged or transmitted; the app works 100% offline.
```

### Шаг 5. Отправка на проверку
Нажмите **Submit to the Store**. Автоматическая проверка установщика и ручная модерация обычно занимают от 1 до 3 рабочих дней.

---

## Как обновлять приложение в Store при новых релизах
1. Соберите новый установщик: `powershell -ExecutionPolicy Bypass -File Installer\build_installer.ps1`
2. Выложите новый `ModernFlyouts_Setup.exe` в новый GitHub Release (например, `v1.4.2`).
3. В Partner Center создайте новое обновление (Submission) и обновите **Package URL** на новую ссылку релиза.
