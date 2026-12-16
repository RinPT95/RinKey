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
    public var freeTonePlacement: Bool = true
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
    public var macroTriggerOnEnter: Bool = false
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
    public var vietnameseColorHex: String = "#16A34A" // Locked Green V
    public var englishColorHex: String = "#DC2626"    // Locked Red E

    public init() {}

    // Safe forward/backward compatible decoder so upgrading from older versions NEVER resets UserDefaults!
    public init(from decoder: Decoder) throws {
        let c = try decoder.container(keyedBy: CodingKeys.self)
        let def = RinAppSettings()
        vietnameseEnabled = try c.decodeIfPresent(Bool.self, forKey: .vietnameseEnabled) ?? def.vietnameseEnabled
        inputMethod = try c.decodeIfPresent(RinInputMethod.self, forKey: .inputMethod) ?? def.inputMethod
        encoding = try c.decodeIfPresent(RinEncoding.self, forKey: .encoding) ?? def.encoding
        spellCheck = try c.decodeIfPresent(Bool.self, forKey: .spellCheck) ?? def.spellCheck
        modernTonePlacement = try c.decodeIfPresent(Bool.self, forKey: .modernTonePlacement) ?? def.modernTonePlacement
        freeTonePlacement = try c.decodeIfPresent(Bool.self, forKey: .freeTonePlacement) ?? def.freeTonePlacement
        restoreWrongSpelling = try c.decodeIfPresent(Bool.self, forKey: .restoreWrongSpelling) ?? def.restoreWrongSpelling
        restoreOnEnter = try c.decodeIfPresent(Bool.self, forKey: .restoreOnEnter) ?? def.restoreOnEnter
        retroactiveAccenting = try c.decodeIfPresent(Bool.self, forKey: .retroactiveAccenting) ?? def.retroactiveAccenting
        autoCapitalizeSentence = try c.decodeIfPresent(Bool.self, forKey: .autoCapitalizeSentence) ?? def.autoCapitalizeSentence
        fixBrowserAutocomplete = try c.decodeIfPresent(Bool.self, forKey: .fixBrowserAutocomplete) ?? def.fixBrowserAutocomplete
        fixSpotlightAndAddressBar = try c.decodeIfPresent(Bool.self, forKey: .fixSpotlightAndAddressBar) ?? def.fixSpotlightAndAddressBar
        macroEnabled = try c.decodeIfPresent(Bool.self, forKey: .macroEnabled) ?? def.macroEnabled
        allowMacroWhenVietnameseOff = try c.decodeIfPresent(Bool.self, forKey: .allowMacroWhenVietnameseOff) ?? def.allowMacroWhenVietnameseOff
        macroTriggerOnTab = try c.decodeIfPresent(Bool.self, forKey: .macroTriggerOnTab) ?? def.macroTriggerOnTab
        macroTriggerOnEnter = try c.decodeIfPresent(Bool.self, forKey: .macroTriggerOnEnter) ?? def.macroTriggerOnEnter
        macros = try c.decodeIfPresent([RinMacroEntry].self, forKey: .macros) ?? def.macros
        autoRememberPerAppState = try c.decodeIfPresent(Bool.self, forKey: .autoRememberPerAppState) ?? def.autoRememberPerAppState
        excludedBundleIds = try c.decodeIfPresent([String].self, forKey: .excludedBundleIds) ?? def.excludedBundleIds
        rememberedAppStates = try c.decodeIfPresent([String: Bool].self, forKey: .rememberedAppStates) ?? def.rememberedAppStates
        cadEnabled = try c.decodeIfPresent(Bool.self, forKey: .cadEnabled) ?? def.cadEnabled
        cadPreset = try c.decodeIfPresent(RinCadPresetMac.self, forKey: .cadPreset) ?? def.cadPreset
        cadFallbackEncoding = try c.decodeIfPresent(RinEncoding.self, forKey: .cadFallbackEncoding) ?? def.cadFallbackEncoding
        cadBundleKeywords = try c.decodeIfPresent(String.self, forKey: .cadBundleKeywords) ?? def.cadBundleKeywords
        switchHotkey = try c.decodeIfPresent(RinSwitchHotkeyPreset.self, forKey: .switchHotkey) ?? def.switchHotkey
        launchAtLogin = try c.decodeIfPresent(Bool.self, forKey: .launchAtLogin) ?? def.launchAtLogin
        playSwitchSound = try c.decodeIfPresent(Bool.self, forKey: .playSwitchSound) ?? def.playSwitchSound
        // Enforce locked brand colors
        vietnameseColorHex = "#16A34A"
        englishColorHex = "#DC2626"
    }
}

public final class RinSettingsStore {
    public static let shared = RinSettingsStore()
    private let defaultsKey = "vn.rinkey.mac.settings.v220"
    private let lock = NSLock()
    private let saveQueue = DispatchQueue(label: "vn.rinkey.mac.settings.save", qos: .utility)
    private var saveWorkItem: DispatchWorkItem?
    private var _settings: RinAppSettings

    public var settings: RinAppSettings {
        get {
            lock.lock()
            defer { lock.unlock() }
            return _settings
        }
        set {
            lock.lock()
            _settings = newValue
            lock.unlock()
        }
    }

    private init() {
        if let data = UserDefaults.standard.data(forKey: defaultsKey),
           let decoded = try? JSONDecoder().decode(RinAppSettings.self, from: data) {
            self._settings = decoded
        } else {
            self._settings = RinAppSettings()
        }
    }

    public func snapshot() -> RinAppSettings {
        lock.lock()
        defer { lock.unlock() }
        return _settings
    }

    public func update(_ mutate: (inout RinAppSettings) -> Void) {
        lock.lock()
        mutate(&_settings)
        lock.unlock()
    }

    public func saveNow() {
        let snap = snapshot()
        if let data = try? JSONEncoder().encode(snap) {
            UserDefaults.standard.set(data, forKey: defaultsKey)
        }
    }

    public func saveDebounced() {
        lock.lock()
        saveWorkItem?.cancel()
        let item = DispatchWorkItem { [weak self] in
            self?.saveNow()
        }
        saveWorkItem = item
        lock.unlock()
        saveQueue.asyncAfter(deadline: .now() + 0.3, execute: item)
    }
}
