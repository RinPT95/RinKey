import Foundation

public enum RinInputMethod: Int, Codable, CaseIterable {
    case telex = 0
    case vni = 1
    case viqr = 2
    case simpleTelex1 = 3
    case simpleTelex2 = 4
    case telexVni = 5

    public var displayName: String {
        switch self {
        case .telex: return "Telex"
        case .vni: return "VNI"
        case .viqr: return "VIQR"
        case .simpleTelex1: return "Telex đơn giản"
        case .simpleTelex2: return "Telex đơn giản 2"
        case .telexVni: return "Telex + VNI"
        }
    }
}

public enum RinEncoding: Int, Codable, CaseIterable {
    case unicode = 0
    case vniWindows = 1
    case tcvn3Abc = 2
    case viqr = 3
    case unicodeCompound = 4

    public var displayName: String {
        switch self {
        case .unicode: return "Unicode"
        case .vniWindows: return "VNI Windows"
        case .tcvn3Abc: return "TCVN3 (ABC)"
        case .viqr: return "VIQR"
        case .unicodeCompound: return "Unicode tổ hợp"
        }
    }
}

public enum RinSwitchHotkeyPreset: Int, Codable, CaseIterable {
    case ctrlShift = 0
    case optionZ = 1
    case ctrlSpace = 2
    case cmdShift = 3

    public var displayName: String {
        switch self {
        case .ctrlShift: return "Control + Shift"
        case .optionZ: return "Option (⌥) + Z"
        case .ctrlSpace: return "Control + Space"
        case .cmdShift: return "Command (⌘) + Shift"
        }
    }
}

public enum RinCadPresetMac: Int, Codable, CaseIterable {
    case autoDetect = 0
    case microStationV8Tcvn3 = 1
    case autoCadTcvn3 = 2
    case autoCadVni = 3
    case autoCadUnicode = 4

    public var displayName: String {
        switch self {
        case .autoDetect: return "Tự động theo ứng dụng CAD"
        case .microStationV8Tcvn3: return "MicroStation V8 / Bản vẽ V8 (TCVN3)"
        case .autoCadTcvn3: return "AutoCAD TCVN3 (.Vn / SHX)"
        case .autoCadVni: return "AutoCAD VNI Windows"
        case .autoCadUnicode: return "AutoCAD Unicode"
        }
    }
}

public struct RinMacroEntry: Codable, Equatable {
    public var trigger: String
    public var replacement: String
    public var enabled: Bool

    public init(trigger: String, replacement: String, enabled: Bool = true) {
        self.trigger = trigger
        self.replacement = replacement
        self.enabled = enabled
    }
}

public struct RinAppSettings: Codable {
    public var vietnameseEnabled: Bool = true
    public var inputMethod: RinInputMethod = .telex
    public var encoding: RinEncoding = .unicode

    public var spellCheck: Bool = true
    public var modernTonePlacement: Bool = true
    public var restoreWrongSpelling: Bool = true
    public var restoreOnEnter: Bool = true
    public var retroactiveAccenting: Bool = true
    public var autoCapitalizeSentence: Bool = false

    // Compatibility fixes for macOS browsers (Safari/Chrome/Arc/Edge), Spotlight, Excel, VS Code
    public var fixBrowserAutocomplete: Bool = true
    public var fixSpotlightAndAddressBar: Bool = true

    // Macros
    public var macroEnabled: Bool = false
    public var allowMacroWhenVietnameseOff: Bool = false
    public var macroTriggerOnTab: Bool = true
    public var macros: [RinMacroEntry] = [
        RinMacroEntry(trigger: "vn", replacement: "Việt Nam"),
        RinMacroEntry(trigger: "dn", replacement: "TP. Đồng Nai"),
        RinMacroEntry(trigger: "rk", replacement: "RinKey - Bộ gõ Tiếng Việt cho macOS & Windows")
    ]

    // Smart Per-App State & CAD
    public var autoRememberPerAppState: Bool = true
    public var excludedBundleIds: [String] = [
        "com.apple.Terminal",
        "com.googlecode.iterm2",
        "com.adobe.Photoshop"
    ]
    public var rememberedAppStates: [String: Bool] = [:]

    // AutoCAD / CAD for Mac support
    public var cadEnabled: Bool = true
    public var cadPreset: RinCadPresetMac = .autoDetect
    public var cadFallbackEncoding: RinEncoding = .tcvn3Abc
    public var cadBundleKeywords: String = "autocad, autodesk, ustation, microstation, bentley, bricscad, zwcad, archicad, vectorworks, sketchup, qgis"

    // Hotkeys & System
    public var switchHotkey: RinSwitchHotkeyPreset = .ctrlShift
    public var launchAtLogin: Bool = false
    public var playSwitchSound: Bool = true
    public var vietnameseColorHex: String = "#16A34A" // Green V
    public var englishColorHex: String = "#DC2626"    // Red E

    public init() {}
}

public final class RinSettingsStore {
    public static let shared = RinSettingsStore()
    private let defaultsKey = "vn.rinkey.mac.settings.v220"
    private let lock = NSLock()
    private var saveWorkItem: DispatchWorkItem?

    public var settings: RinAppSettings

    private init() {
        if let data = UserDefaults.standard.data(forKey: defaultsKey),
           let decoded = try? JSONDecoder().decode(RinAppSettings.self, from: data) {
            self.settings = decoded
        } else {
            self.settings = RinAppSettings()
        }
    }

    public func saveNow() {
        lock.lock()
        let snapshot = settings
        lock.unlock()
        if let data = try? JSONEncoder().encode(snapshot) {
            UserDefaults.standard.set(data, forKey: defaultsKey)
        }
    }

    public func saveDebounced() {
        saveWorkItem?.cancel()
        let item = DispatchWorkItem { [weak self] in
            self?.saveNow()
        }
        saveWorkItem = item
        DispatchQueue.global(qos: .utility).asyncAfter(deadline: .now() + 0.3, execute: item)
    }
}
