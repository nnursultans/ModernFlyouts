import Foundation

public struct AppLanguageOption: Identifiable {
    public let code: String
    public let nativeName: String
    public var id: String { code }
}

public enum LocalizationManager {
    public static let supportedLanguages: [AppLanguageOption] = [
        AppLanguageOption(code: "auto", nativeName: "Auto (System)"),
        AppLanguageOption(code: "en", nativeName: "English"),
        AppLanguageOption(code: "ru", nativeName: "Русский"),
        AppLanguageOption(code: "es", nativeName: "Español"),
        AppLanguageOption(code: "de", nativeName: "Deutsch"),
        AppLanguageOption(code: "fr", nativeName: "Français"),
        AppLanguageOption(code: "tr", nativeName: "Türkçe"),
        AppLanguageOption(code: "zh", nativeName: "中文 (简体)"),
        AppLanguageOption(code: "ja", nativeName: "日本語")
    ]

    public static func resolvedCode(for requested: String) -> String {
        if requested == "auto" || requested.isEmpty {
            let sys = Locale.preferredLanguages.first?.prefix(2).lowercased() ?? "en"
            return tables[sys] != nil ? sys : "en"
        }
        return tables[requested] != nil ? requested : "en"
    }

    public static func text(_ key: String, languageCode: String) -> String {
        let code = resolvedCode(for: languageCode)
        if let val = tables[code]?[key] { return val }
        return tables["en"]?[key] ?? key
    }

    private static let tables: [String: [String: String]] = [
        "en": [
            "tab.studio": "Flyout",
            "tab.appearance": "Appearance",
            "tab.layout": "Layout & Modules",
            "tab.general": "General",
            "studio.title": "ModernFlyouts",
            "studio.subtitle": "Fluent Design HUD for iOS",
            "studio.previewTriggers": "Trigger Flyout Modules",
            "studio.audioMedia": "Audio & Media",
            "studio.brightness": "Brightness",
            "studio.airplane": "Offline / Airplane",
            "studio.capsLock": "Caps Lock",
            "studio.liveActivity": "Live Activity & Dynamic Island",
            "studio.startLive": "Start Live Activity",
            "studio.stopLive": "Stop Live Activity",
            "studio.liveActive": "Active on Lock Screen & Dynamic Island",
            "studio.sandboxNote": "Use hardware volume buttons, sliders, or Live Activity. iOS restricts global overlays over other apps.",
            "flyout.muted": "Mute",
            "flyout.brightness": "Display brightness",
            "flyout.airplaneTitle": "Airplane / Offline Mode",
            "flyout.airplaneOn": "No active network connection",
            "flyout.airplaneOff": "Wireless network connected",
            "flyout.capsOn": "Caps Lock is On",
            "flyout.capsOff": "Caps Lock is Off",
            "flyout.on": "ON",
            "flyout.off": "OFF",
            "flyout.noMedia": "No active track",
            "flyout.noMediaSub": "Play in Apple Music or tap Demo",
            "flyout.demoTrack": "Demo Track",
            "appearance.title": "Appearance & Language",
            "appearance.preview": "Live Preview",
            "appearance.language": "Interface Language",
            "appearance.theme": "Color Theme",
            "appearance.themeSystem": "System",
            "appearance.themeDark": "Dark",
            "appearance.themeLight": "Light",
            "appearance.accent": "Accent Color",
            "appearance.glass": "Glass / Acrylic Blur",
            "appearance.opacity": "Background Opacity",
            "appearance.scale": "Flyout Scale",
            "appearance.corners": "Corner Style",
            "appearance.rounded": "Rounded (iOS / Win 11)",
            "appearance.sharp": "Sharp (Win 10 Classic)",
            "appearance.topBar": "Show Top Control Bar",
            "appearance.animations": "Smooth Spring Animations",
            "layout.title": "Position & Modules",
            "layout.placement": "Screen Anchor (6-Zone)",
            "layout.timeout": "Auto-Hide Timeout",
            "layout.sec": "sec",
            "layout.modules": "Flyout Modules",
            "layout.audio": "Audio & Volume",
            "layout.media": "Media Player Card",
            "layout.trackChange": "Show on Track Change",
            "layout.brightness": "Display Brightness",
            "layout.airplane": "Network / Airplane Status",
            "layout.lockKeys": "Hardware Keyboard Lock Keys",
            "general.title": "General & About",
            "general.haptics": "Haptic Feedback",
            "general.presets": "Presets (.mflyout)",
            "general.export": "Export Preset",
            "general.import": "Import Preset",
            "general.about": "About ModernFlyouts",
            "general.desc": "Native SwiftUI edition of SwiftFlyouts featuring Glassmorphism, Live Activities, Dynamic Island, 8 languages, and .mflyout presets.",
            "general.github": "Open GitHub Repository",
            "general.reset": "Reset All Settings",
            "general.resetConfirm": "Reset all settings to defaults?",
            "general.cancel": "Cancel",
            "general.importedOk": "Preset applied successfully!"
        ],
        "ru": [
            "tab.studio": "Панель",
            "tab.appearance": "Вид",
            "tab.layout": "Модули",
            "tab.general": "Общие",
            "studio.title": "ModernFlyouts",
            "studio.subtitle": "Fluent Design HUD для iOS",
            "studio.previewTriggers": "Проверка индикаторов",
            "studio.audioMedia": "Звук и медиа",
            "studio.brightness": "Яркость",
            "studio.airplane": "Режим полёта",
            "studio.capsLock": "Caps Lock",
            "studio.liveActivity": "Live Activity и Dynamic Island",
            "studio.startLive": "Запустить Live Activity",
            "studio.stopLive": "Остановить Live Activity",
            "studio.liveActive": "Активно на экране блокировки и Dynamic Island",
            "studio.sandboxNote": "Нажимайте кнопки громкости, ползунки или включите Live Activity. Из-за ограничений iOS сторонние приложения не могут рисовать HUD поверх других программ.",
            "flyout.muted": "Выкл",
            "flyout.brightness": "Яркость экрана",
            "flyout.airplaneTitle": "Режим «В самолёте» / Офлайн",
            "flyout.airplaneOn": "Беспроводные сети отключены",
            "flyout.airplaneOff": "Сеть подключена",
            "flyout.capsOn": "Caps Lock включён",
            "flyout.capsOff": "Caps Lock выключен",
            "flyout.on": "ВКЛ",
            "flyout.off": "ВЫКЛ",
            "flyout.noMedia": "Нет активного трека",
            "flyout.noMediaSub": "Включите Apple Music или демо-трек",
            "flyout.demoTrack": "Демо-трек",
            "appearance.title": "Внешний вид и язык",
            "appearance.preview": "Живой предпросмотр",
            "appearance.language": "Язык интерфейса",
            "appearance.theme": "Цветовая тема",
            "appearance.themeSystem": "Системная",
            "appearance.themeDark": "Тёмная",
            "appearance.themeLight": "Светлая",
            "appearance.accent": "Акцентный цвет",
            "appearance.glass": "Размытие Glass / Acrylic",
            "appearance.opacity": "Непрозрачность фона",
            "appearance.scale": "Масштаб панели",
            "appearance.corners": "Стиль углов",
            "appearance.rounded": "Скруглённые (iOS / Win 11)",
            "appearance.sharp": "Прямые (Классика Win 10)",
            "appearance.topBar": "Верхняя панель (TopBar)",
            "appearance.animations": "Плавные анимации",
            "layout.title": "Позиция и модули",
            "layout.placement": "Привязка на экране (6 зон)",
            "layout.timeout": "Время до скрытия",
            "layout.sec": "сек",
            "layout.modules": "Модули индикаторов",
            "layout.audio": "Звук и громкость",
            "layout.media": "Карточка медиаплеера",
            "layout.trackChange": "Показывать при смене трека",
            "layout.brightness": "Яркость экрана",
            "layout.airplane": "Статус сети / Режим полёта",
            "layout.lockKeys": "Клавиши внешней клавиатуры",
            "general.title": "Общие и О программе",
            "general.haptics": "Тактильный отклик (Haptics)",
            "general.presets": "Пресеты (.mflyout)",
            "general.export": "Экспорт пресета",
            "general.import": "Импорт пресета",
            "general.about": "О ModernFlyouts",
            "general.desc": "Нативная версия SwiftFlyouts на SwiftUI с размытием Acrylic, Live Activity, Dynamic Island, 8 языками и пресетами .mflyout.",
            "general.github": "Открыть GitHub",
            "general.reset": "Сбросить все настройки",
            "general.resetConfirm": "Сбросить все настройки к значениям по умолчанию?",
            "general.cancel": "Отмена",
            "general.importedOk": "Пресет успешно применён!"
        ],
        "es": [
            "tab.studio": "Panel", "tab.appearance": "Aspecto", "tab.layout": "Módulos", "tab.general": "General",
            "studio.previewTriggers": "Probar indicadores", "studio.audioMedia": "Audio y Medios", "studio.brightness": "Brillo", "studio.airplane": "Modo avión",
            "appearance.title": "Apariencia e idioma", "appearance.language": "Idioma", "appearance.theme": "Tema", "appearance.accent": "Color de énfasis",
            "layout.title": "Posición y módulos", "general.title": "General y Acerca de", "general.reset": "Restablecer ajustes"
        ],
        "de": [
            "tab.studio": "Flyout", "tab.appearance": "Design", "tab.layout": "Module", "tab.general": "Allgemein",
            "studio.previewTriggers": "Module testen", "studio.audioMedia": "Audio & Medien", "studio.brightness": "Helligkeit", "studio.airplane": "Flugzeugmodus",
            "appearance.title": "Darstellung & Sprache", "appearance.language": "Sprache", "appearance.theme": "Farbschema", "appearance.accent": "Akzentfarbe",
            "layout.title": "Position & Module", "general.title": "Allgemein & Über", "general.reset": "Einstellungen zurücksetzen"
        ],
        "fr": [
            "tab.studio": "Panneau", "tab.appearance": "Apparence", "tab.layout": "Modules", "tab.general": "Général",
            "studio.previewTriggers": "Tester les modules", "studio.audioMedia": "Audio et Média", "studio.brightness": "Luminosité", "studio.airplane": "Mode Avion",
            "appearance.title": "Apparence et langue", "appearance.language": "Langue", "appearance.theme": "Thème", "appearance.accent": "Couleur d'accent",
            "layout.title": "Position et modules", "general.title": "Général et À propos", "general.reset": "Réinitialiser"
        ],
        "tr": [
            "tab.studio": "Panel", "tab.appearance": "Görünüm", "tab.layout": "Modüller", "tab.general": "Genel",
            "studio.previewTriggers": "Modülleri Test Et", "studio.audioMedia": "Ses ve Medya", "studio.brightness": "Parlaklık", "studio.airplane": "Uçak Modu",
            "appearance.title": "Görünüm ve Dil", "appearance.language": "Dil", "appearance.theme": "Tema", "appearance.accent": "Vurgu Rengi",
            "layout.title": "Konum ve Modüller", "general.title": "Genel ve Hakkında", "general.reset": "Ayarları Sıfırla"
        ],
        "zh": [
            "tab.studio": "悬浮窗", "tab.appearance": "外观", "tab.layout": "模块", "tab.general": "常规",
            "studio.previewTriggers": "预览模块", "studio.audioMedia": "音量与媒体", "studio.brightness": "屏幕亮度", "studio.airplane": "飞行模式",
            "appearance.title": "外观与语言", "appearance.language": "界面语言", "appearance.theme": "颜色主题", "appearance.accent": "强调色",
            "layout.title": "位置与模块", "general.title": "常规与关于", "general.reset": "重置所有设置"
        ],
        "ja": [
            "tab.studio": "フライアウト", "tab.appearance": "外観", "tab.layout": "モジュール", "tab.general": "全般",
            "studio.previewTriggers": "モジュールをテスト", "studio.audioMedia": "音量とメディア", "studio.brightness": "明るさ", "studio.airplane": "機内モード",
            "appearance.title": "外観と言語", "appearance.language": "言語", "appearance.theme": "テーマ", "appearance.accent": "アクセント色",
            "layout.title": "配置とモジュール", "general.title": "全般と情報", "general.reset": "設定をリセット"
        ]
    ]
}
