# ModernFlyouts (Fluent Design OSD)

Нативная утилита для Windows 10 / 11 на **C# / WPF**, заменяющая стандартные системные всплывающие индикаторы (OSD) на современные панели в стиле **Fluent Design** с поддержкой аппаратного размытия **Acrylic** (`DWM`).

## Возможности

- **Звук и мультимедиа (`SMTC`):**
  - Ползунок системной громкости, кнопка `Mute` и регулировка колесом мыши над панелью.
  - Интеграция с `GlobalSystemMediaTransportControlsSessionManager`: название трека, исполнитель, имя приложения-источника, обложка альбома, прогресс-бар и кнопки управления (`Play/Pause`, `Previous`, `Next`, `Shuffle`, `Repeat`).
- **Системные индикаторы:**
  - **Яркость экрана:** интерактивный ползунок и отслеживание изменений подсветки через `WMI`.
  - **Режим «В самолёте»:** мониторинг радиомодулей Windows (`Wi-Fi`, `Bluetooth`, `MobileBroadband`).
  - **Клавиши режимов (Lock Keys):** индикация `Caps Lock`, `Num Lock`, `Scroll Lock` и `Insert / Overtype` (с защитой от срабатывания при `Ctrl+Insert` / `Shift+Insert`).
- **Fluent Design и удобство:**
  - Аппаратное размытие **Acrylic** и скруглённые углы Windows 11.
  - Режим без перехвата фокуса (`WS_EX_NOACTIVATE`) — управление звуком и плеером не сворачивает игры и полноэкранные приложения.
  - Свободное перетаскивание панели мышью (`TopBar`) или привязка к 6 зонам экрана (`Сверху слева`, `Снизу по центру` в стиле Win 11 и др.).
  - Автоматическая синхронизация со светлой/тёмной темой Windows, настройка прозрачности, таймера скрытия и отключение отдельных модулей.
  - Работа в системном трее и окно настроек со встроенным блоком демонстрации индикаторов.
- **Собственный установщик Windows (`ModernFlyouts_Setup.exe`):**
  - Однофайловый пошаговый мастер установки с созданием ярлыков, автозапуском, поддержкой тихого режима (`/S`) и программой удаления `Uninstall.exe`, интегрированной в «Установленные приложения» Windows.

## Сборка из исходников

Для сборки не требуется установка сторонних SDK — используется встроенный в Windows компилятор `.NET Framework 4.8` (`MSBuild.exe` и `csc.exe`).

### Сборка приложения
```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```
Готовый файл появится в `bin\Release\ModernFlyouts.exe`.

### Сборка однофайлового установщика (`ModernFlyouts_Setup.exe`)
```powershell
powershell -ExecutionPolicy Bypass -File .\Installer\build_installer.ps1
```
Готовый установщик будет создан в `dist\ModernFlyouts_Setup.exe`.

## Структура проекта

- `Core/` — настройки (`AppSettings`), управление темами (`ThemeManager`), Win32/DWM P/Invoke (`NativeMethods`) и мост `WinRT` (`WinRtBridge`).
- `Modules/` — модули звука (`AudioModule`), медиа (`MediaModule`), яркости (`BrightnessModule`), режима полёта (`AirplaneModeModule`) и клавиш блокировки (`LockKeysModule`).
- `UI/` — всплывающее окно (`FlyoutWindow`), окно настроек (`SettingsWindow`) и иконка системного трея (`TrayIconManager`).
- `Installer/` — генератор многоразмерной иконки `.ico`, мастер установки `SetupWizardProgram.cs`, программа удаления `UninstallerProgram.cs` и скрипт упаковки установщика.
