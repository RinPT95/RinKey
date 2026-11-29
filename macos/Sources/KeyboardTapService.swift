import Cocoa
import Carbon
import ApplicationServices

public final class RinKeyboardTapService {
    private static let injectedMarker: Int64 = 0x52494E4B // "RINK"

    // Numpad virtual keycodes on macOS (NEVER trigger VNI diacritics!)
    private static let numpadKeyCodes: Set<Int64> = [
        0x41, 0x43, 0x45, 0x47, 0x4B, 0x4C, 0x4E,
        0x51, 0x52, 0x53, 0x54, 0x55, 0x56, 0x57, 0x58, 0x59, 0x5B, 0x5C
    ]

    private let engine = RinVietnameseEngine()
    private let stateLock = NSLock()

    private var eventTap: CFMachPort?
    private var runLoopSource: CFRunLoopSource?
    private var isStarted = false

    private var activeBundleId: String = ""
    private var activeAppName: String = ""
    private var effectiveVietnamese: Bool = true
    private var effectiveEncoding: RinEncoding = .unicode
    private var isCurrentAppExcluded: Bool = false
    private var isCurrentAppBrowserOrSpotlight: Bool = false
    private var isCurrentAppCad: Bool = false

    // Modifier-only chord tracker (Ctrl+Shift, Cmd+Shift)
    private var chordActive = false
    private var chordInvalidated = false
    private var peakCtrl = false
    private var peakShift = false
    private var peakOpt = false
    private var peakCmd = false
    private var lastHotkeyMs: UInt64 = 0

    // Word history for instant Backspace retroactive editing in ALL macOS apps
    private struct HistoryWord {
        var unicodeWord: String
        var trailingSpaces: Int
    }
    private var wordHistory: [HistoryWord] = []
    private var probeGen: Int64 = 0
    private var pendingRehydratedWord: String?
    private var pendingRehydratedGen: Int64 = -1

    public var onStateChanged: ((Bool, String, RinEncoding) -> Void)?

    public var isVietnameseActive: Bool { effectiveVietnamese }
    public var currentEncoding: RinEncoding { effectiveEncoding }
    public var currentAppDisplay: String { activeAppName.isEmpty ? activeBundleId : activeAppName }
    public var isTapActive: Bool { eventTap != nil && isStarted }

    public init() {
        let s = RinSettingsStore.shared.settings
        effectiveVietnamese = s.vietnameseEnabled
        effectiveEncoding = s.encoding
        observeWorkspaceEvents()
    }

    deinit {
        stop()
        NSWorkspace.shared.notificationCenter.removeObserver(self)
    }

    public func start() -> Bool {
        if isStarted && eventTap != nil { return true }
        guard AXIsProcessTrusted() else { return false }

        let mask: CGEventMask = (UInt64(1) << UInt64(CGEventType.keyDown.rawValue))
                              | (UInt64(1) << UInt64(CGEventType.flagsChanged.rawValue))
                              | (UInt64(1) << UInt64(CGEventType.leftMouseDown.rawValue))
                              | (UInt64(1) << UInt64(CGEventType.leftMouseUp.rawValue))
                              | (UInt64(1) << UInt64(CGEventType.rightMouseDown.rawValue))

        let userInfo = Unmanaged.passUnretained(self).toOpaque()

        guard let tap = CGEvent.tapCreate(
            tap: .cghidEventTap,
            place: .headInsertEventTap,
            options: .defaultTap,
            eventsOfInterest: mask,
            callback: { (proxy, type, event, refcon) -> Unmanaged<CGEvent>? in
                guard let refcon = refcon else { return Unmanaged.passUnretained(event) }
                let service = Unmanaged<RinKeyboardTapService>.fromOpaque(refcon).takeUnretainedValue()
                return service.handleEvent(proxy: proxy, type: type, event: event)
            },
            userInfo: userInfo
        ) else {
            return false
        }

        eventTap = tap
        let source = CFMachPortCreateRunLoopSource(kCFAllocatorDefault, tap, 0)
        runLoopSource = source
        CFRunLoopAddSource(CFRunLoopGetMain(), source, .commonModes)
        CGEvent.tapEnable(tap: tap, enable: true)
        isStarted = true

        refreshActiveApp(NSWorkspace.shared.frontmostApplication)
        return true
    }

    public func stop() {
        isStarted = false
        if let tap = eventTap {
            CGEvent.tapEnable(tap: tap, enable: false)
        }
        if let source = runLoopSource {
            CFRunLoopRemoveSource(CFRunLoopGetMain(), source, .commonModes)
            runLoopSource = nil
        }
        eventTap = nil
    }

    public func resetTap() {
        stateLock.lock()
        engine.resetWord(resetAutoCap: true)
        clearHistoryAndProbeLocked()
        resetChordLocked()
        stateLock.unlock()

        stop()
        _ = start()
    }

    public func setVietnameseEnabled(_ enabled: Bool, playSound: Bool = true, rememberForApp: Bool = true) {
        stateLock.lock()
        engine.resetWord()
        clearHistoryAndProbeLocked()
        let changed = (effectiveVietnamese != enabled) || (RinSettingsStore.shared.settings.vietnameseEnabled != enabled)
        effectiveVietnamese = enabled
        RinSettingsStore.shared.settings.vietnameseEnabled = enabled
        let bundle = activeBundleId
        let enc = effectiveEncoding
        let appDisp = currentAppDisplay
        if rememberForApp && RinSettingsStore.shared.settings.autoRememberPerAppState && !bundle.isEmpty {
            RinSettingsStore.shared.settings.rememberedAppStates[bundle] = enabled
        }
        stateLock.unlock()

        RinSettingsStore.shared.saveDebounced()
        if changed {
            if playSound && RinSettingsStore.shared.settings.playSwitchSound {
                RinSystemMacService.playSwitchTone(vietnamese: enabled)
            }
            DispatchQueue.main.async { [weak self] in
                self?.onStateChanged?(enabled, appDisp, enc)
            }
        }
    }

    public func syncFromSettings() {
        refreshActiveApp(NSWorkspace.shared.frontmostApplication)
    }

    // MARK: - Workspace & Sleep/Wake Observers

    private func observeWorkspaceEvents() {
        let nc = NSWorkspace.shared.notificationCenter
        nc.addObserver(self, selector: #selector(onAppActivated(_:)), name: NSWorkspace.didActivateApplicationNotification, object: nil)
        nc.addObserver(self, selector: #selector(onSystemWake(_:)), name: NSWorkspace.didWakeNotification, object: nil)
    }

    @objc private func onAppActivated(_ note: Notification) {
        let app = note.userInfo?[NSWorkspace.applicationUserInfoKey] as? NSRunningApplication
        refreshActiveApp(app ?? NSWorkspace.shared.frontmostApplication)
    }

    @objc private func onSystemWake(_ note: Notification) {
        // Auto-recover CGEventTap after MacBook lid open / sleep!
        DispatchQueue.main.asyncAfter(deadline: .now() + 1.0) { [weak self] in
            self?.resetTap()
        }
    }

    private func refreshActiveApp(_ app: NSRunningApplication?) {
        let bundle = app?.bundleIdentifier ?? ""
        let name = app?.localizedName ?? bundle
        let s = RinSettingsStore.shared.settings

        stateLock.lock()
        engine.resetWord(resetAutoCap: true)
        clearHistoryAndProbeLocked()
        activeBundleId = bundle
        activeAppName = name
        isCurrentAppExcluded = s.excludedBundleIds.contains { $0.caseInsensitiveCompare(bundle) == .orderedSame }

        let lowerBundle = bundle.lowercased()
        let lowerName = name.lowercased()
        isCurrentAppBrowserOrSpotlight =
            lowerBundle.contains("safari") || lowerBundle.contains("chrome") || lowerBundle.contains("firefox") ||
            lowerBundle.contains("edgemac") || lowerBundle.contains("brave") || lowerBundle.contains("arc") ||
            lowerBundle.contains("spotlight") || lowerBundle.contains("raycast") || lowerBundle.contains("alfred")

        // AutoCAD / CAD for Mac detection
        isCurrentAppCad = false
        if s.cadEnabled {
            let tokens = s.cadBundleKeywords.split(separator: ",").map { $0.trimmingCharacters(in: .whitespaces).lowercased() }
            for tok in tokens where !tok.isEmpty {
                if lowerBundle.contains(tok) || lowerName.contains(tok) {
                    isCurrentAppCad = true
                    break
                }
            }
        }

        var nextEnc = s.encoding
        if isCurrentAppCad {
            switch s.cadPreset {
            case .autoCadTcvn3: nextEnc = .tcvn3Abc
            case .autoCadVni: nextEnc = .vniWindows
            case .autoCadUnicode: nextEnc = .unicode
            case .autoDetect: nextEnc = s.cadFallbackEncoding
            }
        }
        if bundle == Bundle.main.bundleIdentifier {
            nextEnc = .unicode
            isCurrentAppExcluded = false
            isCurrentAppCad = false
        }
        effectiveEncoding = nextEnc

        var desiredV = s.vietnameseEnabled
        if isCurrentAppExcluded {
            desiredV = false
        } else if s.autoRememberPerAppState, let remembered = s.rememberedAppStates[bundle] {
            desiredV = remembered
        }
        effectiveVietnamese = desiredV
        let disp = currentAppDisplay
        stateLock.unlock()

        DispatchQueue.main.async { [weak self] in
            self?.onStateChanged?(desiredV, disp, nextEnc)
        }
    }

    // MARK: - Core CGEventTap Handler

    private func handleEvent(proxy: CGEventTapProxy, type: CGEventType, event: CGEvent) -> Unmanaged<CGEvent>? {
        // Re-enable immediately if macOS ever timed out the event tap
        if type == .tapDisabledByTimeout || type == .tapDisabledByUserInput {
            if let tap = eventTap { CGEvent.tapEnable(tap: tap, enable: true) }
            return Unmanaged.passUnretained(event)
        }

        // Ignore ONLY RinKey's own injected events!
        if event.getIntegerValueField(.eventSourceUserData) == Self.injectedMarker {
            return Unmanaged.passUnretained(event)
        }

        // Mouse click resets word & schedules retroactive caret probe
        if type == .leftMouseDown || type == .rightMouseDown {
            stateLock.lock()
            engine.resetWord(resetAutoCap: true)
            clearHistoryAndProbeLocked()
            stateLock.unlock()
            return Unmanaged.passUnretained(event)
        }
        if type == .leftMouseUp {
            scheduleCaretProbe(delay: 0.05)
            return Unmanaged.passUnretained(event)
        }

        let flags = event.flags
        let ctrl = flags.contains(.maskControl)
        let shift = flags.contains(.maskShift)
        let opt = flags.contains(.maskAlternate)
        let cmd = flags.contains(.maskCommand)

        // Modifier-only switch chords (Ctrl+Shift, Cmd+Shift)
        if type == .flagsChanged {
            handleFlagsChanged(ctrl: ctrl, shift: shift, opt: opt, cmd: cmd)
            return Unmanaged.passUnretained(event)
        }

        guard type == .keyDown else {
            return Unmanaged.passUnretained(event)
        }

        if chordActive { chordInvalidated = true }

        let keyCode = event.getIntegerValueField(.keyboardEventKeycode)
        let s = RinSettingsStore.shared.settings

        // 1. Fixed Hotkeys: Ctrl + Shift + Option + Cmd + F1 (Force V) / F2 (Force E)
        if ctrl && shift && opt && cmd {
            if keyCode == 0x7A { // F1
                if canFireHotkey() { setVietnameseEnabled(true) }
                return nil
            }
            if keyCode == 0x78 { // F2
                if canFireHotkey() { setVietnameseEnabled(false) }
                return nil
            }
        }

        // 2. Key-based Switch Hotkey presets (Option+Z, Ctrl+Space)
        if s.switchHotkey == .optionZ && opt && !ctrl && !cmd && !shift && keyCode == 0x06 {
            if canFireHotkey() { setVietnameseEnabled(!effectiveVietnamese) }
            return nil
        }
        if s.switchHotkey == .ctrlSpace && ctrl && !opt && !cmd && !shift && keyCode == 0x31 {
            if canFireHotkey() { setVietnameseEnabled(!effectiveVietnamese) }
            return nil
        }

        // 3. Restore word hotkey (Ctrl + Space when not used for switching, or Esc)
        if keyCode == 0x35 && !ctrl && !opt && !cmd { // Escape
            stateLock.lock()
            if engine.hasActiveWord {
                let res = engine.restoreCurrentWordToRaw(encoding: effectiveEncoding)
                engine.resetWord()
                stateLock.unlock()
                if res.handled {
                    injectReplacement(backspaces: res.backspaceCount, text: res.replacementText)
                    return nil
                }
            } else {
                stateLock.unlock()
            }
            return Unmanaged.passUnretained(event)
        }

        // 4. Any Command / Control / Option shortcut (Cmd+Z, Cmd+C, Cmd+V...) -> instant pass-through!
        if cmd || ctrl || opt {
            stateLock.lock()
            engine.resetWord(resetAutoCap: true)
            clearHistoryAndProbeLocked()
            stateLock.unlock()
            return Unmanaged.passUnretained(event)
        }

        // 5. Numpad keys -> always literal digits (never trigger VNI tones!)
        if Self.numpadKeyCodes.contains(keyCode) {
            stateLock.lock()
            engine.resetWord(resetAutoCap: true)
            clearHistoryAndProbeLocked()
            stateLock.unlock()
            return Unmanaged.passUnretained(event)
        }

        // 6. Navigation keys (Arrows, Home, End, PgUp, PgDn, Forward Delete)
        if keyCode == 0x7B || keyCode == 0x7C || keyCode == 0x7D || keyCode == 0x7E ||
           keyCode == 0x73 || keyCode == 0x77 || keyCode == 0x74 || keyCode == 0x79 || keyCode == 0x75 {
            stateLock.lock()
            engine.resetWord(resetAutoCap: true)
            clearHistoryAndProbeLocked()
            stateLock.unlock()
            scheduleCaretProbe(delay: 0.05)
            return Unmanaged.passUnretained(event)
        }

        // 7. Backspace (0x33) — supports stepping back into previous word seamlessly!
        if keyCode == 0x33 {
            stateLock.lock()
            consumePendingProbeLocked()
            probeGen += 1
            if engine.hasActiveWord {
                engine.processBackspace()
            } else if s.retroactiveAccenting && !wordHistory.isEmpty {
                let lastIdx = wordHistory.count - 1
                if wordHistory[lastIdx].trailingSpaces > 0 {
                    wordHistory[lastIdx].trailingSpaces -= 1
                    if wordHistory[lastIdx].trailingSpaces == 0 {
                        let word = wordHistory.removeLast().unicodeWord
                        engine.loadExistingWord(word)
                    }
                } else {
                    let word = wordHistory.removeLast().unicodeWord
                    engine.loadExistingWord(word)
                    engine.processBackspace()
                }
            }
            stateLock.unlock()
            return Unmanaged.passUnretained(event)
        }

        let allowMacros = s.macroEnabled && (effectiveVietnamese || s.allowMacroWhenVietnameseOff)
        if !effectiveVietnamese && !allowMacros {
            return Unmanaged.passUnretained(event)
        }

        // 8. Word boundaries: Space (0x31), Tab (0x30), Return (0x24)
        if keyCode == 0x31 || keyCode == 0x30 || keyCode == 0x24 {
            let swallowed = handleWordBoundary(keyCode: keyCode, allowMacros: allowMacros, settings: s)
            return swallowed ? nil : Unmanaged.passUnretained(event)
        }

        // 9. Extract typed Unicode character natively from CGEvent
        guard let ch = extractChar(from: event) else {
            return Unmanaged.passUnretained(event)
        }

        let isModifierBracket = (s.inputMethod == .telex || s.inputMethod == .telexVni) && (ch == "[" || ch == "]")
        let isViqrPunct = (s.inputMethod == .viqr) && "'`?~.^+".contains(ch)

        if !ch.isLetter && !ch.isNumber && !isModifierBracket && !isViqrPunct {
            stateLock.lock()
            probeGen += 1
            pendingRehydratedWord = nil
            engine.resetWord()
            wordHistory.removeAll(keepingCapacity: true)
            engine.notifySentenceBoundary(ch)
            stateLock.unlock()
            return Unmanaged.passUnretained(event)
        }

        if !effectiveVietnamese {
            if allowMacros {
                stateLock.lock()
                engine.appendRawForMacro(ch)
                stateLock.unlock()
            }
            return Unmanaged.passUnretained(event)
        }

        // 10. Retroactive Rehydration + Vietnamese Engine Processing
        stateLock.lock()
        consumePendingProbeLocked()
        probeGen += 1
        let opts = RinEngineOptions(
            inputMethod: s.inputMethod,
            encoding: effectiveEncoding,
            modernTonePlacement: s.modernTonePlacement,
            spellCheck: s.spellCheck,
            autoCapitalizeSentence: s.autoCapitalizeSentence
        )
        let res = engine.processChar(ch, options: opts)
        stateLock.unlock()

        if res.handled {
            injectReplacement(backspaces: res.backspaceCount, text: res.replacementText)
            return nil
        }

        return Unmanaged.passUnretained(event)
    }

    private func handleWordBoundary(keyCode: Int64, allowMacros: Bool, settings s: RinAppSettings) -> Bool {
        stateLock.lock()
        probeGen += 1
        pendingRehydratedWord = nil

        if !engine.hasActiveWord {
            if keyCode == 0x31 && !wordHistory.isEmpty {
                wordHistory[wordHistory.count - 1].trailingSpaces += 1
            } else {
                wordHistory.removeAll(keepingCapacity: true)
            }
            if keyCode == 0x24 { engine.notifySentenceBoundary("\n") }
            stateLock.unlock()
            return false
        }

        let raw = engine.currentRawWord
        let uni = engine.currentUnicodeWord
        let enc = effectiveEncoding

        // 1. Macro expansion on Space or Tab
        if allowMacros && (keyCode == 0x31 || (keyCode == 0x30 && s.macroTriggerOnTab)) {
            if let rep = matchMacro(raw, uni: uni, macros: s.macros) {
                let encodedMacro = enc == .unicode ? rep : RinEncodingConverter.fromUnicode(rep, to: enc)
                let typedStr = effectiveVietnamese ? (enc == .unicode ? uni : RinEncodingConverter.fromUnicode(uni, to: enc)) : raw
                wordHistory.removeAll(keepingCapacity: true)
                engine.resetWord()
                stateLock.unlock()

                let suffix = keyCode == 0x31 ? " " : ""
                injectReplacement(backspaces: typedStr.count, text: encodedMacro + suffix)
                return true
            }
        }

        // 2. Spell-check auto-restore
        let shouldCheckRestore = effectiveVietnamese && s.spellCheck && s.restoreWrongSpelling &&
            !engine.isRehydratedUnmodified && (keyCode == 0x31 || keyCode == 0x30 || (keyCode == 0x24 && s.restoreOnEnter))

        if shouldCheckRestore && !engine.isCurrentWordValidVietnamese() {
            let restore = engine.restoreCurrentWordToRaw(encoding: enc)
            if keyCode == 0x31 { pushHistoryLocked(raw) } else { wordHistory.removeAll(keepingCapacity: true) }
            engine.resetWord()
            if keyCode == 0x24 { engine.notifySentenceBoundary("\n") }
            stateLock.unlock()
            if restore.handled {
                injectReplacement(backspaces: restore.backspaceCount, text: restore.replacementText)
            }
            return false
        }

        if keyCode == 0x31 { pushHistoryLocked(uni) } else { wordHistory.removeAll(keepingCapacity: true) }
        engine.resetWord()
        if keyCode == 0x24 { engine.notifySentenceBoundary("\n") }
        stateLock.unlock()
        return false
    }

    private func matchMacro(_ raw: String, uni: String, macros: [RinMacroEntry]) -> String? {
        for m in macros where m.enabled {
            if m.trigger == raw || m.trigger == uni { return m.replacement }
        }
        for m in macros where m.enabled {
            if m.trigger.caseInsensitiveCompare(raw) == .orderedSame || m.trigger.caseInsensitiveCompare(uni) == .orderedSame {
                return m.replacement
            }
        }
        return nil
    }

    // MARK: - Atomic Key Injection (macOS Safari/Chrome/Spotlight/AutoCAD Optimized)

    private func injectReplacement(backspaces: Int, text: String) {
        let src = CGEventSource(stateID: .hidSystemState)

        // Safe Spotlight/Browser address-bar autocomplete clear via harmless Space+Delete (never jumps cursor right!)
        if backspaces > 0 && isCurrentAppBrowserOrSpotlight && RinSettingsStore.shared.settings.fixBrowserAutocomplete {
            postUnicodeChar(src: src, ch: " ")
            postKeyTap(src: src, keyCode: 0x33)
        }

        if backspaces > 0 {
            for _ in 0..<backspaces {
                postKeyTap(src: src, keyCode: 0x33) // kVK_Delete (Backspace)
            }
        }

        if !text.isEmpty {
            let scalars = Array(text)
            for ch in scalars {
                if ch == "\n" {
                    postKeyTap(src: src, keyCode: 0x24, flags: .maskShift) // Shift+Return for multi-line macros
                    continue
                }
                var utf16 = Array(String(ch).utf16)
                if let down = CGEvent(keyboardEventSource: src, virtualKey: 0, keyDown: true),
                   let up = CGEvent(keyboardEventSource: src, virtualKey: 0, keyDown: false) {
                    down.setIntegerValueField(.eventSourceUserData, value: Self.injectedMarker)
                    up.setIntegerValueField(.eventSourceUserData, value: Self.injectedMarker)
                    down.keyboardSetUnicodeString(stringLength: utf16.count, unicodeString: &utf16)
                    up.keyboardSetUnicodeString(stringLength: utf16.count, unicodeString: &utf16)
                    down.post(tap: .cgAnnotatedSessionEventTap)
                    up.post(tap: .cgAnnotatedSessionEventTap)
                }
            }
        }
    }

    private func postUnicodeChar(src: CGEventSource?, ch: Character) {
        var utf16 = Array(String(ch).utf16)
        if let down = CGEvent(keyboardEventSource: src, virtualKey: 0, keyDown: true),
           let up = CGEvent(keyboardEventSource: src, virtualKey: 0, keyDown: false) {
            down.setIntegerValueField(.eventSourceUserData, value: Self.injectedMarker)
            up.setIntegerValueField(.eventSourceUserData, value: Self.injectedMarker)
            down.keyboardSetUnicodeString(stringLength: utf16.count, unicodeString: &utf16)
            up.keyboardSetUnicodeString(stringLength: utf16.count, unicodeString: &utf16)
            down.post(tap: .cgAnnotatedSessionEventTap)
            up.post(tap: .cgAnnotatedSessionEventTap)
        }
    }

    private func postKeyTap(src: CGEventSource?, keyCode: CGKeyCode, flags: CGEventFlags = []) {
        if let down = CGEvent(keyboardEventSource: src, virtualKey: keyCode, keyDown: true),
           let up = CGEvent(keyboardEventSource: src, virtualKey: keyCode, keyDown: false) {
            down.flags = flags
            up.flags = flags
            down.setIntegerValueField(.eventSourceUserData, value: Self.injectedMarker)
            up.setIntegerValueField(.eventSourceUserData, value: Self.injectedMarker)
            down.post(tap: .cgAnnotatedSessionEventTap)
            up.post(tap: .cgAnnotatedSessionEventTap)
        }
    }

    private func extractChar(from event: CGEvent) -> Character? {
        var len = 0
        var buf = [UniChar](repeating: 0, count: 4)
        event.keyboardGetUnicodeString(maxStringLength: 4, actualStringLength: &len, unicodeString: &buf)
        guard len == 1 else { return nil }
        guard let scalar = UnicodeScalar(buf[0]) else { return nil }
        return Character(scalar)
    }

    // MARK: - Modifier Chord & Caret Probe Helpers

    private func handleFlagsChanged(ctrl: Bool, shift: Bool, opt: Bool, cmd: Bool) {
        let anyDown = ctrl || shift || opt || cmd
        if anyDown {
            if !chordActive {
                chordActive = true
                chordInvalidated = false
                peakCtrl = false; peakShift = false; peakOpt = false; peakCmd = false
            }
            if ctrl { peakCtrl = true }
            if shift { peakShift = true }
            if opt { peakOpt = true }
            if cmd { peakCmd = true }
        } else if chordActive {
            let preset = RinSettingsStore.shared.settings.switchHotkey
            if !chordInvalidated && canFireHotkey() {
                if preset == .ctrlShift && peakCtrl && peakShift && !peakOpt && !peakCmd {
                    setVietnameseEnabled(!effectiveVietnamese)
                } else if preset == .cmdShift && peakCmd && peakShift && !peakCtrl && !peakOpt {
                    setVietnameseEnabled(!effectiveVietnamese)
                }
            }
            resetChordLocked()
        }
    }

    private func resetChordLocked() {
        chordActive = false
        chordInvalidated = false
        peakCtrl = false; peakShift = false; peakOpt = false; peakCmd = false
    }

    private func pushHistoryLocked(_ word: String) {
        guard RinSettingsStore.shared.settings.retroactiveAccenting, !word.isEmpty else { return }
        if wordHistory.count >= 16 { wordHistory.removeFirst() }
        wordHistory.append(HistoryWord(unicodeWord: word, trailingSpaces: 1))
    }

    private func clearHistoryAndProbeLocked() {
        wordHistory.removeAll(keepingCapacity: true)
        probeGen += 1
        pendingRehydratedWord = nil
        pendingRehydratedGen = -1
    }

    private func scheduleCaretProbe(delay: TimeInterval) {
        let s = RinSettingsStore.shared.settings
        guard s.retroactiveAccenting && effectiveVietnamese else { return }
        stateLock.lock()
        probeGen += 1
        let myGen = probeGen
        pendingRehydratedWord = nil
        let enc = effectiveEncoding
        stateLock.unlock()

        DispatchQueue.global(qos: .userInitiated).asyncAfter(deadline: .now() + delay) { [weak self] in
            guard let self = self else { return }
            guard let raw = RinMacCaretWordReader.readWordBeforeCaret(), !raw.isEmpty else { return }
            let uni = enc == .unicode ? raw : RinEncodingConverter.toUnicode(raw, from: enc)
            guard !uni.isEmpty else { return }
            self.stateLock.lock()
            if self.probeGen == myGen {
                self.pendingRehydratedWord = uni
                self.pendingRehydratedGen = myGen
            }
            self.stateLock.unlock()
        }
    }

    private func consumePendingProbeLocked() {
        guard RinSettingsStore.shared.settings.retroactiveAccenting && !engine.hasActiveWord else { return }
        if pendingRehydratedGen == probeGen, let w = pendingRehydratedWord, !w.isEmpty {
            pendingRehydratedWord = nil
            pendingRehydratedGen = -1
            engine.loadExistingWord(w)
        }
    }

    private func canFireHotkey() -> Bool {
        let now = UInt64(Date().timeIntervalSince1970 * 1000)
        if now - lastHotkeyMs < 90 { return false }
        lastHotkeyMs = now
        return true
    }
}
