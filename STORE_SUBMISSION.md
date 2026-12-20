# Инструкция по публикации в Microsoft Store (Win32 EXE)

Проект подготовлен к публикации в **Microsoft Store** как классическое Win32-приложение (`.exe`-установщик хостится напрямую на GitHub Releases — переписывать приложение в MSIX и ограничивать права песочницей не требуется).

## Что уже готово в проекте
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
