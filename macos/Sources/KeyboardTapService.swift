import Cocoa
import Carbon
import ApplicationServices

public final class RinKeyboardTapService {
    private static let injectedMarker: Int64 = 0x52494E4B // "RINK"
    private static let viLocale = Locale(identifier: "vi_VN")

    // Numpad virtual keycodes on macOS (NEVER trigger VNI diacritics!)
    private static let numpadKeyCodes: Set<Int64> = [
        0x41, 0x43, 0x45, 0x47, 0x4B, 0x4C, 0x4E,
        0x51, 0x52, 0x53, 0x54, 0x55, 0x56, 0x57, 0x58, 0x59, 0x5B, 0x5C
    ]

    private let engine = RinVietnameseEngine()
    private let stateLock = NSLock()
    private let lifecycleLock = NSLock()

    // Cached CGEventSource (eliminates repeated allocations on every keystroke!)
    private let eventSource: CGEventSource? = CGEventSource(stateID: .hidSystemState)

    // Dedicated high-priority background CFRunLoop thread (isolates typing 100% from AppKit UI!)
    private var tapThread: Thread?
    private var tapRunLoop: CFRunLoop?
    private var eventTap: CFMachPort?
    private var runLoopSource: CFRunLoopSource?
    private var isStarted = false

    // Zero-copy cached scalar flags + O(1) macro maps for hot-path keyDown
    private var cachedInputMethod: RinInputMethod = .telex
    private var cachedSpellCheck: Bool = true
    private var cachedModernTone: Bool = true
    private var cachedFreeTone: Bool = true
    private var cachedRestoreWrong: Bool = true
    private var cachedRestoreOnEnter: Bool = true
    private var cachedRetroactive: Bool = true
    private var cachedAutoCap: Bool = false
    private var cachedMacroEnabled: Bool = false
    private var cachedMacroWhenOff: Bool = false
    private var cachedMacroTab: Bool = true
    private var cachedMacroEnter: Bool = false
    private var cachedSwitchHotkey: RinSwitchHotkeyPreset = .ctrlShift
    private var cachedMacroExact: [String: String] = [:]
    private var cachedMacroLower: [String: String] = [:]

    private var activeBundleId: String = ""
    private var activeAppName: String = ""
    private var effectiveVietnamese: Bool = true
    private var effectiveEncoding: RinEncoding = .unicode
    private var isCurrentAppExcluded: Bool = false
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

    public var isVietnameseActive: Bool {
        stateLock.lock(); defer { stateLock.unlock() }
        return effectiveVietnamese
    }
    public var currentEncoding: RinEncoding {
        stateLock.lock(); defer { stateLock.unlock() }
        return effectiveEncoding
    }
    public var currentAppDisplay: String {
        stateLock.lock(); defer { stateLock.unlock() }
        return activeAppName.isEmpty ? activeBundleId : activeAppName
    }
    public var isTapActive: Bool {
        lifecycleLock.lock(); defer { lifecycleLock.unlock() }
        return eventTap != nil && isStarted
    }

    public init() {
        syncCachedFlags()
        let s = RinSettingsStore.shared.snapshot()
        effectiveVietnamese = s.vietnameseEnabled
        effectiveEncoding = s.encoding
        observeWorkspaceEvents()
    }

    deinit {
        stop()
        NSWorkspace.shared.notificationCenter.removeObserver(self)
    }

    private func syncCachedFlags() {
        let s = RinSettingsStore.shared.snapshot()
        var exact: [String: String] = [:]
        var lower: [String: String] = [:]
        for m in s.macros where m.enabled && !m.trigger.isEmpty {
            exact[m.trigger] = m.replacement
            let lk = m.trigger.lowercased()
            if lower[lk] == nil { lower[lk] = m.replacement }
        }

        stateLock.lock()
        cachedInputMethod = s.inputMethod
        cachedSpellCheck = s.spellCheck
        cachedModernTone = s.modernTonePlacement
        cachedFreeTone = s.freeTonePlacement
        cachedRestoreWrong = s.restoreWrongSpelling
        cachedRestoreOnEnter = s.restoreOnEnter
        cachedRetroactive = s.retroactiveAccenting
        cachedAutoCap = s.autoCapitalizeSentence
        cachedMacroEnabled = s.macroEnabled
        cachedMacroWhenOff = s.allowMacroWhenVietnameseOff
        cachedMacroTab = s.macroTriggerOnTab
        cachedMacroEnter = s.macroTriggerOnEnter
        cachedSwitchHotkey = s.switchHotkey
        cachedMacroExact = exact
        cachedMacroLower = lower
        stateLock.unlock()
    }

    public func start() -> Bool {
        lifecycleLock.lock()
        defer { lifecycleLock.unlock() }

        if isStarted && eventTap != nil { return true }
        guard AXIsProcessTrusted() else { return false }

        syncCachedFlags()
        let readySem = DispatchSemaphore(value: 0)
        var startSuccess = false

        let thread = Thread { [weak self] in
            guard let self = self else { readySem.signal(); return }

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
                readySem.signal()
                return
            }

            let rl = CFRunLoopGetCurrent()
            let source = CFMachPortCreateRunLoopSource(kCFAllocatorDefault, tap, 0)
            self.eventTap = tap
            self.runLoopSource = source
            self.tapRunLoop = rl
            self.isStarted = true
            startSuccess = true

            CFRunLoopAddSource(rl, source, .commonModes)
            CGEvent.tapEnable(tap: tap, enable: true)
            readySem.signal()

            CFRunLoopRun()

            CGEvent.tapEnable(tap: tap, enable: false)
            if let src = source {
                CFRunLoopRemoveSource(rl, src, .commonModes)
            }
            self.lifecycleLock.lock()
            if self.eventTap === tap {
                self.runLoopSource = nil
                self.eventTap = nil
                self.tapRunLoop = nil
                self.isStarted = false
            }
            self.lifecycleLock.unlock()
        }

        thread.name = "RinKey_macOS_EventTap"
        thread.qualityOfService = .userInteractive
        tapThread = thread
        thread.start()

        _ = readySem.wait(timeout: .now() + 2.0)
        if startSuccess {
            DispatchQueue.main.async { [weak self] in
                self?.refreshActiveApp(NSWorkspace.shared.frontmostApplication)
            }
        }
        return startSuccess
    }

    public func stop() {
        lifecycleLock.lock()
        let rl = tapRunLoop
        let tap = eventTap
        isStarted = false
        lifecycleLock.unlock()

        if let tap = tap {
            CGEvent.tapEnable(tap: tap, enable: false)
        }
        if let rl = rl {
            CFRunLoopStop(rl)
        }
        tapThread = nil
    }

    public func resetTap() {
        stateLock.lock()
        engine.resetWord(resetAutoCap: true)
        clearHistoryAndProbeLocked()
        resetChordLocked()
        stateLock.unlock()

        stop()
        DispatchQueue.global(qos: .userInteractive).asyncAfter(deadline: .now() + 0.08) { [weak self] in
            _ = self?.start()
        }
    }

    public func setVietnameseEnabled(_ enabled: Bool, playSound: Bool = true, rememberForApp: Bool = true) {
        let snap = RinSettingsStore.shared.snapshot()
        stateLock.lock()
        engine.resetWord()
        clearHistoryAndProbeLocked()
        let changed = (effectiveVietnamese != enabled) || (snap.vietnameseEnabled != enabled)
        effectiveVietnamese = enabled
        let bundle = activeBundleId
        let enc = effectiveEncoding
        let appDisp = activeAppName.isEmpty ? activeBundleId : activeAppName
        let soundOn = playSound && snap.playSwitchSound
        stateLock.unlock()

        DispatchQueue.global(qos: .utility).async { [weak self] in
            RinSettingsStore.shared.update { s in
                s.vietnameseEnabled = enabled
                if rememberForApp && s.autoRememberPerAppState && !bundle.isEmpty {
                    s.rememberedAppStates[bundle] = enabled
                }
            }
            RinSettingsStore.shared.saveDebounced()
            if changed {
                if soundOn { RinSystemMacService.playSwitchTone(vietnamese: enabled) }
                DispatchQueue.main.async {
                    self?.onStateChanged?(enabled, appDisp, enc)
                }
            }
        }
    }

    public func syncFromSettings() {
        syncCachedFlags()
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
        DispatchQueue.main.asyncAfter(deadline: .now() + 1.0) { [weak self] in
            self?.resetTap()
        }
    }

    private func refreshActiveApp(_ app: NSRunningApplication?) {
        let bundle = app?.bundleIdentifier ?? ""
        let name = app?.localizedName ?? bundle
        let s = RinSettingsStore.shared.snapshot()

        stateLock.lock()
        engine.resetWord(resetAutoCap: true)
        clearHistoryAndProbeLocked()
        activeBundleId = bundle
        activeAppName = name
        isCurrentAppExcluded = s.excludedBundleIds.contains { $0.caseInsensitiveCompare(bundle) == .orderedSame }

        let lowerBundle = bundle.lowercased()
        let lowerName = name.lowercased()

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
            case .microStationV8Tcvn3, .autoCadTcvn3: nextEnc = .tcvn3Abc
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
        let disp = activeAppName.isEmpty ? activeBundleId : activeAppName
        stateLock.unlock()

        DispatchQueue.main.async { [weak self] in
            self?.onStateChanged?(desiredV, disp, nextEnc)
        }
    }

    // MARK: - Core CGEventTap Handler (Dedicated UserInteractive Thread!)

    private func handleEvent(proxy: CGEventTapProxy, type: CGEventType, event: CGEvent) -> Unmanaged<CGEvent>? {
        if type == .tapDisabledByTimeout || type == .tapDisabledByUserInput {
            if let tap = eventTap { CGEvent.tapEnable(tap: tap, enable: true) }
            return Unmanaged.passUnretained(event)
        }

        if event.getIntegerValueField(.eventSourceUserData) == Self.injectedMarker {
            return Unmanaged.passUnretained(event)
        }

        if type == .leftMouseDown || type == .rightMouseDown {
            stateLock.lock()
            engine.resetWord(resetAutoCap: true)
            clearHistoryAndProbeLocked()
            stateLock.unlock()
            return Unmanaged.passUnretained(event)
        }
        if type == .leftMouseUp {
            if cachedRetroactive && effectiveVietnamese {
                scheduleCaretProbe(delay: 0.05)
            }
            return Unmanaged.passUnretained(event)
        }

        let flags = event.flags
        let ctrl = flags.contains(.maskControl)
        let shift = flags.contains(.maskShift)
        let opt = flags.contains(.maskAlternate)
        let cmd = flags.contains(.maskCommand)

        if type == .flagsChanged {
            handleFlagsChanged(ctrl: ctrl, shift: shift, opt: opt, cmd: cmd)
            return Unmanaged.passUnretained(event)
        }

        guard type == .keyDown else {
            return Unmanaged.passUnretained(event)
        }

        if chordActive { chordInvalidated = true }

        let keyCode = event.getIntegerValueField(.keyboardEventKeycode)

        // 1. Fixed Hotkeys: Ctrl + Shift + Option + Cmd + F1 (Force V) / F2 (Force E)
        if ctrl && shift && opt && cmd {
            if keyCode == 0x7A { if canFireHotkey() { setVietnameseEnabled(true) }; return nil }
            if keyCode == 0x78 { if canFireHotkey() { setVietnameseEnabled(false) }; return nil }
        }

        // 2. Switch Hotkey presets (Option+Z, Ctrl+Space) — protected inside Excluded Apps (Terminal/iTerm2/Photoshop)
        if !isCurrentAppExcluded {
            let switchPreset = cachedSwitchHotkey
            if switchPreset == .optionZ && opt && !ctrl && !cmd && !shift && keyCode == 0x06 {
                if canFireHotkey() { setVietnameseEnabled(!effectiveVietnamese) }
                return nil
            }
            if switchPreset == .ctrlSpace && ctrl && !opt && !cmd && !shift && keyCode == 0x31 {
                if canFireHotkey() { setVietnameseEnabled(!effectiveVietnamese) }
                return nil
            }
        }

        // 3. Escape restores active word to raw keys
        if keyCode == 0x35 && !ctrl && !opt && !cmd {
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

        // 4. Instant pass-through for Cmd / Ctrl / Option shortcuts (Cmd+Z, Cmd+C, Cmd+V...)
        if cmd || ctrl || opt {
            stateLock.lock()
            if engine.hasActiveWord { engine.resetWord(resetAutoCap: true) }
            clearHistoryAndProbeLocked()
            stateLock.unlock()
            return Unmanaged.passUnretained(event)
        }

        // 5. Numpad keys -> always literal digits
        if Self.numpadKeyCodes.contains(keyCode) {
            stateLock.lock()
            if engine.hasActiveWord { engine.resetWord(resetAutoCap: true) }
            clearHistoryAndProbeLocked()
            stateLock.unlock()
            return Unmanaged.passUnretained(event)
        }

        // 6. Navigation keys
        if keyCode == 0x7B || keyCode == 0x7C || keyCode == 0x7D || keyCode == 0x7E ||
           keyCode == 0x73 || keyCode == 0x77 || keyCode == 0x74 || keyCode == 0x79 || keyCode == 0x75 {
            stateLock.lock()
            if engine.hasActiveWord { engine.resetWord(resetAutoCap: true) }
            clearHistoryAndProbeLocked()
            stateLock.unlock()
            if cachedRetroactive && effectiveVietnamese {
                scheduleCaretProbe(delay: 0.05)
            }
            return Unmanaged.passUnretained(event)
        }

        // 7. Backspace (0x33)
        if keyCode == 0x33 {
            stateLock.lock()
            consumePendingProbeLocked()
            probeGen += 1
            if engine.hasActiveWord {
                engine.processBackspace()
            } else if cachedRetroactive && !wordHistory.isEmpty {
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

        let allowMacros = cachedMacroEnabled && (effectiveVietnamese || cachedMacroWhenOff)
        if !effectiveVietnamese && !allowMacros {
            return Unmanaged.passUnretained(event)
        }

        // 8. Word boundaries: Space (0x31), Tab (0x30), Return (0x24)
        if keyCode == 0x31 || keyCode == 0x30 || keyCode == 0x24 {
            let swallowed = handleWordBoundary(keyCode: keyCode, allowMacros: allowMacros)
            return swallowed ? nil : Unmanaged.passUnretained(event)
        }

        guard let ch = extractChar(from: event) else {
            return Unmanaged.passUnretained(event)
        }

        let method = cachedInputMethod
        let isModifierBracket = (method == .telex || method == .telexVni) && (ch == "[" || ch == "]")
        // Fixed: includes '(' for VIQR breve (ă = a()!
        let isViqrPunct = (method == .viqr) && "'`?~.^+(".contains(ch)

        if !ch.isLetter && !ch.isNumber && !isModifierBracket && !isViqrPunct {
            var punctMacroAction: (Int, String)?
            stateLock.lock()
            probeGen += 1
            pendingRehydratedWord = nil
            if allowMacros && engine.hasActiveWord && ".,!?:;".contains(ch) {
                let raw = engine.currentRawWord
                let uni = engine.currentUnicodeWord
                let enc = effectiveEncoding
                if let rep = matchMacroLocked(raw, uni: uni) {
                    let encodedMacro = enc == .unicode ? rep : RinEncodingConverter.fromUnicode(rep, to: enc)
                    let typedStr = effectiveVietnamese ? (enc == .unicode ? uni : RinEncodingConverter.fromUnicode(uni, to: enc)) : raw
                    punctMacroAction = (typedStr.count, encodedMacro)
                }
            }
            engine.resetWord()
            wordHistory.removeAll(keepingCapacity: true)
            engine.notifySentenceBoundary(ch)
            stateLock.unlock()

            if let (bs, text) = punctMacroAction {
                injectReplacement(backspaces: bs, text: text + String(ch))
                return nil
            }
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

        // 9. Retroactive Rehydration + Vietnamese Engine Processing (Zero-Copy Options)
        stateLock.lock()
        consumePendingProbeLocked()
        probeGen += 1
        let opts = RinEngineOptions(
            inputMethod: method,
            encoding: effectiveEncoding,
            modernTonePlacement: cachedModernTone,
            freeTonePlacement: cachedFreeTone,
            spellCheck: cachedSpellCheck,
            autoCapitalizeSentence: cachedAutoCap
        )
        let res = engine.processChar(ch, options: opts)
        stateLock.unlock()

        if res.handled {
            injectReplacement(backspaces: res.backspaceCount, text: res.replacementText)
            return nil
        }

        return Unmanaged.passUnretained(event)
    }

    private func handleWordBoundary(keyCode: Int64, allowMacros: Bool) -> Bool {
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

        let triggerMacro = allowMacros &&
            (keyCode == 0x31 || (keyCode == 0x30 && cachedMacroTab) || (keyCode == 0x24 && cachedMacroEnter))

        if triggerMacro, let rep = matchMacroLocked(raw, uni: uni) {
            let encodedMacro = enc == .unicode ? rep : RinEncodingConverter.fromUnicode(rep, to: enc)
            let typedStr = effectiveVietnamese ? (enc == .unicode ? uni : RinEncodingConverter.fromUnicode(uni, to: enc)) : raw
            wordHistory.removeAll(keepingCapacity: true)
            engine.resetWord()
            if keyCode == 0x24 { engine.notifySentenceBoundary("\n") }
            stateLock.unlock()

            let suffix = keyCode == 0x31 ? " " : ""
            injectReplacement(backspaces: typedStr.count, text: encodedMacro + suffix)
            return true
        }

        let shouldCheckRestore = effectiveVietnamese && cachedSpellCheck && cachedRestoreWrong &&
            !engine.isRehydratedUnmodified && (keyCode == 0x31 || keyCode == 0x30 || (keyCode == 0x24 && cachedRestoreOnEnter))

        if shouldCheckRestore && !engine.isCurrentWordValidVietnamese() {
            let restore = engine.restoreCurrentWordToRaw(encoding: enc)
            if keyCode == 0x31 { pushHistoryLocked(raw) } else { wordHistory.removeAll(keepingCapacity: true) }
            engine.resetWord()
            if keyCode == 0x24 { engine.notifySentenceBoundary("\n") }
            stateLock.unlock()
            if restore.handled {
                if keyCode == 0x31 {
                    injectReplacement(backspaces: restore.backspaceCount, text: restore.replacementText + " ")
                    return true
                }
                injectReplacement(backspaces: restore.backspaceCount, text: restore.replacementText)
                postKeyTap(keyCode: CGKeyCode(keyCode))
                return true
            }
            return false
        }

        if keyCode == 0x31 { pushHistoryLocked(uni) } else { wordHistory.removeAll(keepingCapacity: true) }
        engine.resetWord()
        if keyCode == 0x24 { engine.notifySentenceBoundary("\n") }
        stateLock.unlock()
        return false
    }

    private func matchMacroLocked(_ raw: String, uni: String) -> String? {
        if let exact = cachedMacroExact[raw] ?? cachedMacroExact[uni] {
            return exact
        }
        let candidate = !raw.isEmpty ? raw : uni
        if let ciRep = cachedMacroLower[raw.lowercased()] ?? cachedMacroLower[uni.lowercased()] {
            if candidate.count > 1 && candidate.allSatisfy({ !$0.isLetter || $0.isUppercase }) {
                return ciRep.uppercased(with: Self.viLocale)
            }
            if let first = candidate.first, first.isUppercase, let rFirst = ciRep.first {
                return String(rFirst).uppercased(with: Self.viLocale) + ciRep.dropFirst()
            }
            return ciRep
        }
        return nil
    }

    // MARK: - Ultra-Fast Batched Unicode Key Injection (Up to 20 UTF-16 units per single CGEvent!)

    private func injectReplacement(backspaces: Int, text: String) {
        if backspaces > 0 {
            for _ in 0..<backspaces {
                postKeyTap(keyCode: 0x33) // kVK_Delete (Backspace)
            }
        }

        guard !text.isEmpty else { return }

        let lines = text.split(separator: "\n", omittingEmptySubsequences: false)
        for (lineIdx, segment) in lines.enumerated() {
            if lineIdx > 0 {
                postKeyTap(keyCode: 0x24, flags: .maskShift) // Shift+Return
            }
            if !segment.isEmpty {
                let allUnits = Array(segment.utf16)
                var offset = 0
                while offset < allUnits.count {
                    let chunkEnd = min(offset + 20, allUnits.count)
                    var chunk = Array(allUnits[offset..<chunkEnd])
                    if let down = CGEvent(keyboardEventSource: eventSource, virtualKey: 0, keyDown: true),
                       let up = CGEvent(keyboardEventSource: eventSource, virtualKey: 0, keyDown: false) {
                        down.setIntegerValueField(.eventSourceUserData, value: Self.injectedMarker)
                        up.setIntegerValueField(.eventSourceUserData, value: Self.injectedMarker)
                        down.keyboardSetUnicodeString(stringLength: chunk.count, unicodeString: &chunk)
                        up.keyboardSetUnicodeString(stringLength: chunk.count, unicodeString: &chunk)
                        down.post(tap: .cgAnnotatedSessionEventTap)
                        up.post(tap: .cgAnnotatedSessionEventTap)
                    }
                    offset = chunkEnd
                }
            }
        }
    }

    private func postKeyTap(keyCode: CGKeyCode, flags: CGEventFlags = []) {
        if let down = CGEvent(keyboardEventSource: eventSource, virtualKey: keyCode, keyDown: true),
           let up = CGEvent(keyboardEventSource: eventSource, virtualKey: keyCode, keyDown: false) {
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
        guard len == 1, let scalar = UnicodeScalar(buf[0]) else { return nil }
        return Character(scalar)
    }

    // MARK: - Modifier Chord & Caret Probe Helpers

    private func handleFlagsChanged(ctrl: Bool, shift: Bool, opt: Bool, cmd: Bool) {
        var shouldToggle = false
        var nextVietnamese = false

        stateLock.lock()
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
            let preset = cachedSwitchHotkey
            let matchedPreset =
                (preset == .ctrlShift && peakCtrl && peakShift && !peakOpt && !peakCmd) ||
                (preset == .cmdShift && peakCmd && peakShift && !peakCtrl && !peakOpt)
            if !chordInvalidated && !isCurrentAppExcluded && matchedPreset && canFireHotkeyLocked() {
                shouldToggle = true
                nextVietnamese = !effectiveVietnamese
            }
            resetChordLocked()
        }
        stateLock.unlock()

        if shouldToggle {
            setVietnameseEnabled(nextVietnamese)
        }
    }

    private func resetChordLocked() {
        chordActive = false
        chordInvalidated = false
        peakCtrl = false; peakShift = false; peakOpt = false; peakCmd = false
    }

    private func pushHistoryLocked(_ word: String) {
        guard cachedRetroactive, !word.isEmpty else { return }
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
        stateLock.lock()
        guard cachedRetroactive && effectiveVietnamese else {
            stateLock.unlock()
            return
        }
        probeGen += 1
        let myGen = probeGen
        pendingRehydratedWord = nil
        let enc = effectiveEncoding
        let bId = activeBundleId
        let aName = activeAppName
        stateLock.unlock()

        if RinMacCaretWordReader.shouldSkipCrossProcessAxProbe(bundleId: bId, appName: aName) {
            return
        }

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
        guard cachedRetroactive && !engine.hasActiveWord else { return }
        if pendingRehydratedGen == probeGen, let w = pendingRehydratedWord, !w.isEmpty {
            pendingRehydratedWord = nil
            pendingRehydratedGen = -1
            engine.loadExistingWord(w)
        }
    }

    private func canFireHotkeyLocked() -> Bool {
        let now = DispatchTime.now().uptimeNanoseconds / 1_000_000
        if now >= lastHotkeyMs && (now - lastHotkeyMs) < 85 { return false }
        lastHotkeyMs = now
        return true
    }

    private func canFireHotkey() -> Bool {
        stateLock.lock()
        defer { stateLock.unlock() }
        return canFireHotkeyLocked()
    }
}
