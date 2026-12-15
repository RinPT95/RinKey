import Foundation

public enum RinVowelShape: UInt8 {
    case none = 0
    case circumflex = 1 // â, ê, ô
    case breve = 2      // ă
    case horn = 3       // ơ, ư
}

public enum RinToneMark: UInt8 {
    case none = 0
    case acute = 1      // sắc
    case grave = 2      // huyền
    case hookAbove = 3  // hỏi
    case tilde = 4      // ngã
    case dotBelow = 5   // nặng
}

public enum RinSlotOrigin: UInt8 {
    case normal = 0
    case standaloneW = 1
    case standaloneLBracket = 2
    case standaloneRBracket = 3
}

public struct RinEngineOptions {
    public var inputMethod: RinInputMethod
    public var encoding: RinEncoding
    public var modernTonePlacement: Bool
    public var freeTonePlacement: Bool
    public var spellCheck: Bool
    public var autoCapitalizeSentence: Bool

    public init(
        inputMethod: RinInputMethod,
        encoding: RinEncoding,
        modernTonePlacement: Bool,
        freeTonePlacement: Bool = true,
        spellCheck: Bool,
        autoCapitalizeSentence: Bool
    ) {
        self.inputMethod = inputMethod
        self.encoding = encoding
        self.modernTonePlacement = modernTonePlacement
        self.freeTonePlacement = freeTonePlacement
        self.spellCheck = spellCheck
        self.autoCapitalizeSentence = autoCapitalizeSentence
    }
}

public struct RinProcessResult {
    public var handled: Bool = false
    public var backspaceCount: Int = 0
    public var replacementText: String = ""
    public var currentWordUnicode: String = ""
}

public final class RinVietnameseEngine {
    private struct CharSlot {
        var baseLower: Character
        var isUpper: Bool
        var shape: RinVowelShape = .none
        var tone: RinToneMark = .none
        var isStrokedD: Bool = false
        var origin: RinSlotOrigin = .normal
        var upperForced: Bool = false

        func renderUnicode() -> Character {
            if baseLower == "d" && isStrokedD {
                return isUpper ? "Đ" : "đ"
            }
            let ch = RinVietnameseEngine.composeVowel(baseLower, shape, tone)
            if isUpper {
                return Character(String(ch).uppercased())
            }
            return ch
        }
    }

    private static let undoToneAcute: UInt32 = 1 << 0
    private static let undoToneGrave: UInt32 = 1 << 1
    private static let undoToneHook: UInt32  = 1 << 2
    private static let undoToneTilde: UInt32 = 1 << 3
    private static let undoToneDot: UInt32   = 1 << 4
    private static let undoStrokeD: UInt32   = 1 << 5
    private static let undoCircA: UInt32     = 1 << 6
    private static let undoCircE: UInt32     = 1 << 7
    private static let undoCircO: UInt32     = 1 << 8
    private static let undoBreveHorn: UInt32 = 1 << 9
    private static let undoLBracket: UInt32  = 1 << 10
    private static let undoRBracket: UInt32  = 1 << 11

    private static let validInitials: Set<String> = [
        "", "b","c","ch","d","đ","g","gh","gi","h","k","kh","l","m","n","ng","ngh","nh",
        "p","ph","q","qu","r","s","t","th","tr","v","x"
    ]
    private static let validFinals: Set<String> = ["", "c","ch","m","n","ng","nh","p","t"]
    private static let stopFinals: Set<String> = ["c","ch","p","t"]

    // Flat O(1) array lookup table (zero String interpolation / hashing per keystroke!)
    private static let fastComposeTable: [Character] = {
        var table = [Character](repeating: "\0", count: 6 * 24)
        func addRow(_ vi: Int, _ shape: RinVowelShape, _ row: String) {
            let offset = vi * 24 + Int(shape.rawValue) * 6
            for (ti, ch) in row.enumerated() {
                table[offset + ti] = ch
            }
        }
        addRow(0, .none, "aáàảãạ")
        addRow(0, .breve, "ăắằẳẵặ")
        addRow(0, .circumflex, "âấầẩẫậ")
        addRow(1, .none, "eéèẻẽẹ")
        addRow(1, .circumflex, "êếềểễệ")
        addRow(2, .none, "iíìỉĩị")
        addRow(3, .none, "oóòỏõọ")
        addRow(3, .circumflex, "ôốồổỗộ")
        addRow(3, .horn, "ơớờởỡợ")
        addRow(4, .none, "uúùủũụ")
        addRow(4, .horn, "ưứừửữự")
        addRow(5, .none, "yýỳỷỹỵ")
        return table
    }()

    private static let reverseUnicodeMap: [Character: CharSlot] = {
        var map: [Character: CharSlot] = [:]
        let defs: [(Character, RinVowelShape, String)] = [
            ("a", .none, "aáàảãạ"), ("a", .breve, "ăắằẳẵặ"), ("a", .circumflex, "âấầẩẫậ"),
            ("e", .none, "eéèẻẽẹ"), ("e", .circumflex, "êếềểễệ"),
            ("i", .none, "iíìỉĩị"),
            ("o", .none, "oóòỏõọ"), ("o", .circumflex, "ôốồổỗộ"), ("o", .horn, "ơớờởỡợ"),
            ("u", .none, "uúùủũụ"), ("u", .horn, "ưứừửữự"),
            ("y", .none, "yýỳỷỹỵ")
        ]
        let tones: [RinToneMark] = [.none, .acute, .grave, .hookAbove, .tilde, .dotBelow]
        for (base, shape, row) in defs {
            for (ti, ch) in row.enumerated() {
                let tone = tones[ti]
                map[ch] = CharSlot(baseLower: base, isUpper: false, shape: shape, tone: tone)
                let up = Character(String(ch).uppercased())
                map[up] = CharSlot(baseLower: base, isUpper: true, shape: shape, tone: tone)
            }
        }
        map["đ"] = CharSlot(baseLower: "d", isUpper: false, isStrokedD: true)
        map["Đ"] = CharSlot(baseLower: "d", isUpper: true, isStrokedD: true)
        return map
    }()

    private var slots: [CharSlot] = []
    private var rawKeys: String = ""
    private var lastRenderedUnicode: String = ""
    private var undoneMask: UInt32 = 0
    private var wordRestoredToRaw: Bool = false
    private var expectSentenceCap: Bool = false
    private var isRehydrated: Bool = false
    private var rehydratedModified: Bool = false

    public var currentRawWord: String { rawKeys }
    public var currentUnicodeWord: String { lastRenderedUnicode }
    public var hasActiveWord: Bool { !slots.isEmpty || (wordRestoredToRaw && !rawKeys.isEmpty) }
    public var isRehydratedUnmodified: Bool { isRehydrated && !rehydratedModified }

    public init() {}

    public func resetWord(resetAutoCap: Bool = false) {
        slots.removeAll(keepingCapacity: true)
        rawKeys.removeAll(keepingCapacity: true)
        lastRenderedUnicode = ""
        undoneMask = 0
        wordRestoredToRaw = false
        isRehydrated = false
        rehydratedModified = false
        if resetAutoCap { expectSentenceCap = false }
    }

    public func loadExistingWord(_ word: String) {
        resetWord(resetAutoCap: true)
        guard !word.isEmpty else { return }
        let nfc = word.precomposedStringWithCanonicalMapping
        for ch in nfc {
            if let slot = Self.reverseUnicodeMap[ch] {
                slots.append(slot)
            } else {
                let s = String(ch)
                let lo = Character(s.lowercased())
                slots.append(CharSlot(baseLower: lo, isUpper: s != s.lowercased()))
            }
        }
        rawKeys = nfc
        lastRenderedUnicode = renderCurrentUnicode()
        isRehydrated = true
        rehydratedModified = false
    }

    public func notifySentenceBoundary(_ ch: Character) {
        if ch == "." || ch == "!" || ch == "?" || ch == "\n" {
            expectSentenceCap = true
        }
    }

    public func appendRawForMacro(_ ch: Character) {
        rawKeys.append(ch)
        let s = String(ch)
        slots.append(CharSlot(baseLower: Character(s.lowercased()), isUpper: s != s.lowercased()))
        lastRenderedUnicode = rawKeys
    }

    public func processBackspace() {
        if wordRestoredToRaw {
            if !rawKeys.isEmpty { rawKeys.removeLast() }
            if !slots.isEmpty { slots.removeLast() }
            if rawKeys.isEmpty {
                resetWord()
            } else {
                lastRenderedUnicode = rawKeys
            }
            return
        }

        if slots.isEmpty {
            if !rawKeys.isEmpty { resetWord() }
            return
        }

        slots.removeLast()
        if slots.isEmpty {
            resetWord()
            return
        }

        if !rawKeys.isEmpty { rawKeys.removeLast() }
        lastRenderedUnicode = renderCurrentUnicode()
    }

    public func restoreCurrentWordToRaw(encoding: RinEncoding) -> RinProcessResult {
        guard !slots.isEmpty, !wordRestoredToRaw, !isRehydratedUnmodified else { return RinProcessResult() }
        let curEnc = fastEncode(lastRenderedUnicode, encoding)
        if rawKeys == curEnc { return RinProcessResult() }
        wordRestoredToRaw = true
        lastRenderedUnicode = rawKeys
        return RinProcessResult(handled: true, backspaceCount: curEnc.count, replacementText: rawKeys, currentWordUnicode: rawKeys)
    }

    public func isCurrentWordValidVietnamese() -> Bool {
        if slots.isEmpty { return true }
        if !slots.contains(where: { $0.shape != .none || $0.tone != .none || $0.isStrokedD }) { return true }

        let vi = vowelNucleusIndices()
        if vi.isEmpty {
            // v2.8.4: consonant-only abbreviations containing đ/Đ (QĐ, NĐ, HĐ, BĐS, HĐND, PGĐ) are valid.
            if slots.count > 8 { return false }
            if slots.contains(where: { $0.shape != .none || $0.tone != .none || !$0.baseLower.isLetter }) { return false }
            return slots.contains(where: { $0.isStrokedD })
        }
        if vi.count > 3 || !isContiguous(vi) { return false }

        let lastV = vi.last!
        for i in (lastV + 1)..<slots.count {
            if Self.isVowel(slots[i].baseLower) { return false }
        }

        let initStr = sliceConsonants(0..<vi[0])
        let finStr = sliceConsonants((lastV + 1)..<slots.count)
        if !Self.validInitials.contains(initStr) || !Self.validFinals.contains(finStr) { return false }

        if Self.stopFinals.contains(finStr) {
            for s in slots {
                if s.tone != .none && s.tone != .acute && s.tone != .dotBelow { return false }
            }
        }

        let finLen = slots.count - 1 - lastV

        // 1. 'ă' (Breve) NEVER occurs in open syllables (fixes "law", "raw", "saw")
        for idx in vi where slots[idx].shape == .breve && finLen == 0 {
            return false
        }

        // 2. Lone 'â' NEVER stands alone in an open syllable
        if vi.count == 1 && finLen == 0 && slots[vi[0]].baseLower == "a" && slots[vi[0]].shape == .circumflex {
            return false
        }

        // 3. Closed multi-vowel syllables ONLY occur with valid Vietnamese medial/diphthong nuclei
        if vi.count >= 2 && finLen > 0 && !isValidClosedMultiVowelNucleus(vi) {
            return false
        }

        // 4. Open multi-vowel syllables ONLY occur with valid Vietnamese diphthongs/triphthongs
        if vi.count >= 2 && finLen == 0 && !isValidOpenMultiVowelNucleus(vi) {
            return false
        }

        return true
    }

    private func isValidOpenMultiVowelNucleus(_ vi: [Int]) -> Bool {
        if vi.count == 2 {
            let s0 = slots[vi[0]], s1 = slots[vi[1]]
            let b0 = s0.baseLower, b1 = s1.baseLower
            let sh0 = s0.shape, sh1 = s1.shape
            if b0 == "a" && sh0 == .none && (b1 == "i" || b1 == "o") && sh1 == .none { return true }
            if b0 == "a" && (sh0 == .none || sh0 == .circumflex) && (b1 == "u" || b1 == "y") && sh1 == .none { return true }
            if b0 == "e" && sh0 == .none && b1 == "o" && sh1 == .none { return true }
            if b0 == "e" && sh0 == .circumflex && b1 == "u" && sh1 == .none { return true }
            if b0 == "i" && sh0 == .none && (b1 == "a" || b1 == "u") && sh1 == .none { return true }
            if b0 == "o" && sh0 == .none && (b1 == "a" || b1 == "e") && sh1 == .none { return true }
            if b0 == "o" && (sh0 == .none || sh0 == .circumflex || sh0 == .horn) && b1 == "i" && sh1 == .none { return true }
            if b0 == "u" && (sh0 == .none || sh0 == .horn) && (b1 == "a" || b1 == "i") && sh1 == .none { return true }
            if b0 == "u" && sh0 == .none && b1 == "e" && sh1 == .circumflex { return true }
            if b0 == "u" && (sh0 == .none || sh0 == .horn) && b1 == "o" && sh1 == .horn { return true }
            if b0 == "u" && sh0 == .horn && b1 == "u" && sh1 == .none { return true }
            if b0 == "u" && sh0 == .none && b1 == "y" && sh1 == .none { return true }
            if b0 == "y" && sh0 == .none && b1 == "u" && sh1 == .none &&
               vi[0] == 2 && slots[0].baseLower == "q" && slots[1].baseLower == "u" { return true }
            return false
        }
        if vi.count == 3 {
            let s0 = slots[vi[0]], s1 = slots[vi[1]], s2 = slots[vi[2]]
            let b0 = s0.baseLower, b1 = s1.baseLower, b2 = s2.baseLower
            let sh0 = s0.shape, sh1 = s1.shape, sh2 = s2.shape
            if (b0 == "i" || b0 == "y") && sh0 == .none && b1 == "e" && sh1 == .circumflex && b2 == "u" && sh2 == .none { return true }
            if b0 == "o" && sh0 == .none && b1 == "a" && sh1 == .none && (b2 == "i" || b2 == "o" || b2 == "y") && sh2 == .none { return true }
            if b0 == "o" && sh0 == .none && b1 == "e" && sh1 == .none && b2 == "o" && sh2 == .none { return true }
            if b0 == "u" && sh0 == .none && b1 == "a" && sh1 == .circumflex && b2 == "y" && sh2 == .none { return true }
            if b0 == "u" && sh0 == .none && b1 == "o" && sh1 == .circumflex && b2 == "i" && sh2 == .none { return true }
            if b0 == "u" && sh0 == .horn && b1 == "o" && sh1 == .horn && (b2 == "i" || b2 == "u") && sh2 == .none { return true }
            if b0 == "u" && sh0 == .none && b1 == "y" && sh1 == .none && (b2 == "a" || b2 == "u") && sh2 == .none { return true }
            return false
        }
        return false
    }

    private func isValidClosedMultiVowelNucleus(_ vi: [Int]) -> Bool {
        if vi.count == 2 {
            let s0 = slots[vi[0]], s1 = slots[vi[1]]
            let b0 = s0.baseLower, b1 = s1.baseLower
            let sh0 = s0.shape, sh1 = s1.shape
            if b0 == "o" && sh0 == .none && b1 == "a" && (sh1 == .none || sh1 == .breve) { return true }
            if b0 == "o" && sh0 == .none && b1 == "e" && sh1 == .none { return true }
            if b0 == "o" && sh0 == .none && b1 == "o" && sh1 == .none { return true }
            if b0 == "u" && sh0 == .none && b1 == "a" && sh1 == .circumflex { return true }
            if b0 == "u" && sh0 == .none && b1 == "e" && sh1 == .circumflex { return true }
            if b0 == "u" && sh0 == .none && b1 == "y" && sh1 == .none { return true }
            if (b0 == "i" || b0 == "y") && sh0 == .none && b1 == "e" && sh1 == .circumflex { return true }
            if b0 == "u" && sh0 == .none && b1 == "o" && sh1 == .circumflex { return true }
            if b0 == "u" && sh0 == .horn && b1 == "o" && sh1 == .horn { return true }
            return false
        }
        if vi.count == 3 {
            let s0 = slots[vi[0]], s1 = slots[vi[1]], s2 = slots[vi[2]]
            return s0.baseLower == "u" && s0.shape == .none &&
                   s1.baseLower == "y" && s1.shape == .none &&
                   s2.baseLower == "e" && s2.shape == .circumflex
        }
        return false
    }

    public func processChar(_ inputChar: Character, options opt: RinEngineOptions) -> RinProcessResult {
        if wordRestoredToRaw {
            rawKeys.append(inputChar)
            return RinProcessResult()
        }

        var ch = inputChar
        var autoCapTriggered = false
        if opt.autoCapitalizeSentence && expectSentenceCap && slots.isEmpty && ch.isLetter {
            let up = Character(String(ch).uppercased())
            if up != ch {
                ch = up
                autoCapTriggered = true
            }
            expectSentenceCap = false
        } else if ch.isLetter || ch.isNumber {
            expectSentenceCap = false
        }

        let str = String(ch)
        let lower = Character(str.lowercased())
        let isUpper = (str != str.lowercased())
        let prevEncoded = fastEncode(lastRenderedUnicode, opt.encoding)

        // 0. Telex bracket shorthands: '[' -> 'ơ', '[[' -> '['; ']' -> 'ư', ']]' -> ']' (Code-safe for arr[0]!)
        if (opt.inputMethod == .telex || opt.inputMethod == .telexVni) && (lower == "[" || lower == "]") {
            let flag = lower == "[" ? Self.undoLBracket : Self.undoRBracket
            let origin: RinSlotOrigin = lower == "[" ? .standaloneLBracket : .standaloneRBracket
            if let last = slots.last, last.origin == origin {
                slots[slots.count - 1] = CharSlot(baseLower: lower, isUpper: isUpper)
                undoneMask |= flag
                rawKeys.append(ch)
                rehydratedModified = true
                return buildDiffResult(prevEncoded: prevEncoded, encoding: opt.encoding)
            }
            if (undoneMask & flag) == 0 && canApplyBracketShorthand(lower) {
                slots.append(CharSlot(baseLower: lower == "[" ? "o" : "u", isUpper: isUpper, shape: .horn, origin: origin))
                if lower == "[" && slots.count >= 2 {
                    let prevIdx = slots.count - 2
                    let isQu = prevIdx == 1 && slots[0].baseLower == "q"
                    if !isQu && slots[prevIdx].baseLower == "u" && slots[prevIdx].shape == .none {
                        slots[prevIdx].shape = .horn
                    }
                }
                rawKeys.append(ch)
                rehydratedModified = true
                _ = rebalanceTone(modern: opt.modernTonePlacement, spellCheck: opt.spellCheck)
                return buildDiffResult(prevEncoded: prevEncoded, encoding: opt.encoding)
            }
            if !slots.isEmpty && (undoneMask & flag) == 0 {
                resetWord()
                return RinProcessResult()
            }
            slots.append(CharSlot(baseLower: lower, isUpper: isUpper))
            rawKeys.append(ch)
            lastRenderedUnicode = renderCurrentUnicode()
            return RinProcessResult(handled: false, currentWordUnicode: lastRenderedUnicode)
        }

        // 1. Tone marks
        if let reqTone = getTone(for: lower, method: opt.inputMethod), !slots.isEmpty {
            let tFlag = toneUndoFlag(reqTone)
            if (undoneMask & tFlag) == 0 {
                var toggledOff = false
                if tryApplyTone(reqTone, modern: opt.modernTonePlacement, free: opt.freeTonePlacement, spellCheck: opt.spellCheck, toggledOff: &toggledOff) {
                    rawKeys.append(ch)
                    rehydratedModified = true
                    if toggledOff {
                        undoneMask |= tFlag
                        slots.append(CharSlot(baseLower: lower, isUpper: isUpper))
                    }
                    return buildDiffResult(prevEncoded: prevEncoded, encoding: opt.encoding)
                }
            }
        }

        // 2. Stroke 'đ'
        if isStrokeDTrigger(lower, method: opt.inputMethod), !slots.isEmpty, (undoneMask & Self.undoStrokeD) == 0 {
            var undone = false
            if tryApplyStrokeD(trigger: lower, inputUpper: isUpper, free: opt.freeTonePlacement, undone: &undone) {
                rawKeys.append(ch)
                rehydratedModified = true
                if undone {
                    undoneMask |= Self.undoStrokeD
                    slots.append(CharSlot(baseLower: lower, isUpper: isUpper))
                }
                return buildDiffResult(prevEncoded: prevEncoded, encoding: opt.encoding)
            }
        }

        // 3. Circumflex (â, ê, ô)
        var circUndone = false
        var circFlag: UInt32 = 0
        if tryApplyCircumflex(lower, opt: opt, undone: &circUndone, flag: &circFlag) {
            rawKeys.append(ch)
            rehydratedModified = true
            if circUndone {
                undoneMask |= circFlag
                slots.append(CharSlot(baseLower: lower, isUpper: isUpper))
            }
            _ = rebalanceTone(modern: opt.modernTonePlacement, spellCheck: opt.spellCheck)
            return buildDiffResult(prevEncoded: prevEncoded, encoding: opt.encoding)
        }

        // 4. Breve / Horn (ă, ơ, ư, ươ) + Fixed ww -> w, WW -> W, giw -> giư!
        var hornUndone = false
        var replacedInPlace = false
        if tryApplyBreveHorn(lower, isUpper: isUpper, opt: opt, undone: &hornUndone, replacedInPlace: &replacedInPlace) {
            rawKeys.append(ch)
            rehydratedModified = true
            if hornUndone {
                undoneMask |= Self.undoBreveHorn
                if !replacedInPlace {
                    slots.append(CharSlot(baseLower: lower, isUpper: isUpper))
                }
            }
            _ = rebalanceTone(modern: opt.modernTonePlacement, spellCheck: opt.spellCheck)
            return buildDiffResult(prevEncoded: prevEncoded, encoding: opt.encoding)
        }

        // 5. Regular letter append + Bidirectional ưo / uơ promotion
        if ch.isLetter {
            rawKeys.append(ch)
            slots.append(CharSlot(baseLower: lower, isUpper: isUpper))
            let promoted = tryPromoteUoHornOnContinuation()
            let moved = rebalanceTone(modern: opt.modernTonePlacement, spellCheck: opt.spellCheck)
            if promoted || moved || autoCapTriggered || opt.encoding != .unicode {
                rehydratedModified = true
                return buildDiffResult(prevEncoded: prevEncoded, encoding: opt.encoding)
            }
            lastRenderedUnicode = renderCurrentUnicode()
            return RinProcessResult(handled: false, currentWordUnicode: lastRenderedUnicode)
        }

        resetWord()
        return RinProcessResult()
    }

    // MARK: - Phonology Helpers

    private func canApplyBracketShorthand(_ bracketLower: Character) -> Bool {
        if slots.isEmpty { return true }
        if slots.count == 2 && slots[0].baseLower == "g" && !slots[0].isStrokedD &&
           slots[1].baseLower == "i" && slots[1].shape == .none && slots[1].tone == .none {
            return true
        }
        if bracketLower == "[" && slots.count == 2 && slots[0].baseLower == "q" &&
           slots[1].baseLower == "u" && slots[1].shape == .none && slots[1].tone == .none {
            return true
        }
        let vi = vowelNucleusIndices()
        if vi.isEmpty {
            return Self.validInitials.contains(sliceConsonants(0..<slots.count))
        }
        if bracketLower == "[" && vi.count == 1 && vi[0] == slots.count - 1 &&
           slots.last?.baseLower == "u" && Self.validInitials.contains(sliceConsonants(0..<vi[0])) {
            return true
        }
        return false
    }

    private func vowelNucleusIndices() -> [Int] {
        var vi: [Int] = []
        let n = slots.count
        for i in 0..<n {
            let b = slots[i].baseLower
            if !Self.isVowel(b) { continue }
            if i == 1 && slots[0].baseLower == "q" && b == "u" && n > 2 && Self.isVowel(slots[2].baseLower) { continue }
            if i == 1 && slots[0].baseLower == "g" && !slots[0].isStrokedD && b == "i" && n > 2 && Self.isVowel(slots[2].baseLower) { continue }
            vi.append(i)
        }
        return vi
    }

    private func isContiguous(_ vi: [Int]) -> Bool {
        guard vi.count > 1 else { return true }
        for i in 1..<vi.count {
            if vi[i] != vi[i - 1] + 1 { return false }
        }
        return true
    }

    private func sliceConsonants(_ range: Range<Int>) -> String {
        var s = ""
        for i in range {
            s.append(slots[i].isStrokedD ? "đ" : slots[i].baseLower)
        }
        return s
    }

    private func hasValidInitial(before firstVowelIdx: Int, enforce: Bool) -> Bool {
        if !enforce { return true }
        return Self.validInitials.contains(sliceConsonants(0..<firstVowelIdx))
    }

    private func hasValidCoda(after lastVowelIdx: Int) -> Bool {
        let fin = sliceConsonants((lastVowelIdx + 1)..<slots.count)
        return Self.validFinals.contains(fin)
    }

    /// đ only ever opens a syllable: a 'd' may be stroked only when no vowel precedes it.
    private func noVowel(before index: Int) -> Bool {
        var i = 0
        while i < index && i < slots.count {
            if Self.isVowel(slots[i].baseLower) { return false }
            i += 1
        }
        return true
    }

    private func hasAnyVowel() -> Bool {
        return slots.contains(where: { Self.isVowel($0.baseLower) })
    }

    /// v2.8.4 free-style stroke-D: dd → đ, QDD → QĐ, qdd → qđ, QDDD → QDD, QdD → QĐ, BDDS → BĐS, HDDND → HĐND,
    /// VNI qd9 → qđ, Telex duongfwd → đường. English double-d words after plain vowels (add, odd, reddit) stay untouched.
    private func tryApplyStrokeD(trigger: Character, inputUpper: Bool, free: Bool, undone: inout Bool) -> Bool {
        let count = slots.count
        guard count > 0 && count <= 8 else { return false }
        let explicitNonD = trigger != "d"
        let lastIdx = count - 1

        // 1. Adjacent toggle on the trailing 'd' slot.
        if slots[lastIdx].baseLower == "d" {
            if slots[lastIdx].isStrokedD {
                slots[lastIdx].isStrokedD = false
                if slots[lastIdx].upperForced {
                    slots[lastIdx].isUpper = false
                    slots[lastIdx].upperForced = false
                }
                undone = true
                return true
            }
            let canStroke = noVowel(before: lastIdx)
            if canStroke {
                slots[lastIdx].isStrokedD = true
                if inputUpper && !slots[lastIdx].isUpper {
                    slots[lastIdx].isUpper = true
                    slots[lastIdx].upperForced = true
                }
                return true
            }
            return false
        }

        // 2. Non-adjacent free placement.
        if !free { return false }
        if explicitNonD {
            var i = lastIdx
            while i >= 0 {
                if slots[i].baseLower == "d" && (slots[i].isStrokedD || noVowel(before: i)) {
                    if slots[i].isStrokedD {
                        slots[i].isStrokedD = false
                        if slots[i].upperForced { slots[i].isUpper = false; slots[i].upperForced = false }
                        undone = true
                    } else {
                        slots[i].isStrokedD = true
                    }
                    return true
                }
                i -= 1
            }
            return false
        }

        if count <= 7 && slots[0].baseLower == "d" && hasAnyVowel() {
            if slots[0].isStrokedD {
                slots[0].isStrokedD = false
                if slots[0].upperForced { slots[0].isUpper = false; slots[0].upperForced = false }
                undone = true
            } else {
                slots[0].isStrokedD = true
                if inputUpper && !slots[0].isUpper {
                    slots[0].isUpper = true
                    slots[0].upperForced = true
                }
            }
            return true
        }
        return false
    }

    private func canApplyCircumflex(at slotIdx: Int, vstr: String, pos: Int) -> Bool {
        switch slots[slotIdx].baseLower {
        case "a":
            return vstr == "a" || ((vstr == "au" || vstr == "ay") && pos == 0) || ((vstr == "ua" || vstr == "uay") && pos == 1)
        case "e":
            return vstr == "e" || (vstr == "eu" && pos == 0) ||
                   ((vstr == "ie" || vstr == "ye" || vstr == "ue" || vstr == "ieu" || vstr == "yeu") && pos == 1) ||
                   (vstr == "uye" && pos == 2)
        case "o":
            return vstr == "o" || (vstr == "oi" && pos == 0) || ((vstr == "uo" || vstr == "uoi") && pos == 1)
        default:
            return false
        }
    }

    private func tryApplyCircumflex(_ lower: Character, opt: RinEngineOptions, undone: inout Bool, flag: inout UInt32) -> Bool {
        let isTelexLike = opt.inputMethod == .telex || opt.inputMethod == .simpleTelex1 || opt.inputMethod == .simpleTelex2 || opt.inputMethod == .telexVni
        let isGeneric = ((opt.inputMethod == .vni || opt.inputMethod == .telexVni) && lower == "6") || (opt.inputMethod == .viqr && lower == "^")
        let targetBase: Character? = (!isGeneric && isTelexLike && (lower == "a" || lower == "e" || lower == "o")) ? lower : nil
        if !isGeneric && targetBase == nil { return false }

        let vi = vowelNucleusIndices()
        guard !vi.isEmpty, isContiguous(vi),
              hasValidInitial(before: vi[0], enforce: opt.spellCheck),
              hasValidCoda(after: vi.last!) else { return false }

        let vstr = String(vi.map { slots[$0].baseLower })
        for p in stride(from: vi.count - 1, through: 0, by: -1) {
            let idx = vi[p]
            if !opt.freeTonePlacement && idx != slots.count - 1 { continue }
            let b = slots[idx].baseLower
            let match = isGeneric ? (b == "a" || b == "e" || b == "o") : (b == targetBase)
            if !match { continue }
            let f: UInt32 = (b == "a") ? Self.undoCircA : ((b == "e") ? Self.undoCircE : Self.undoCircO)
            if (undoneMask & f) != 0 { continue }
            if !canApplyCircumflex(at: idx, vstr: vstr, pos: p) { continue }

            if slots[idx].shape == .circumflex {
                slots[idx].shape = .none
                undone = true
                flag = f
            } else {
                slots[idx].shape = .circumflex
                // Prevent Frankenstein "ưô" when switching "ươ" -> "uô"
                if b == "o" && p == 1 && (vstr == "uo" || vstr == "uoi") {
                    let uIdx = vi[0]
                    if slots[uIdx].shape == .horn {
                        slots[uIdx].shape = .none
                        slots[uIdx].origin = .normal
                    }
                }
            }
            return true
        }
        return false
    }

    private func tryApplyBreveHorn(_ lower: Character, isUpper: Bool, opt: RinEngineOptions, undone: inout Bool, replacedInPlace: inout Bool) -> Bool {
        if (undoneMask & Self.undoBreveHorn) != 0 { return false }

        let isTelex = opt.inputMethod == .telex || opt.inputMethod == .telexVni
        let isWLike = (isTelex || opt.inputMethod == .simpleTelex1 || opt.inputMethod == .simpleTelex2) && lower == "w"
        let isVni = opt.inputMethod == .vni || opt.inputMethod == .telexVni
        let isHornKey = (isVni && lower == "7") || (opt.inputMethod == .viqr && lower == "+")
        let isBreveKey = (isVni && lower == "8") || (opt.inputMethod == .viqr && lower == "(")

        if !isWLike && !isHornKey && !isBreveKey { return false }

        // Standalone 'w' -> 'ư', pressing 'w' again -> replace in-place with literal 'w' (WW -> W, ww -> w, giww -> giw)!
        if isWLike, let last = slots.last, last.origin == .standaloneW {
            slots[slots.count - 1] = CharSlot(baseLower: "w", isUpper: last.isUpper)
            undone = true
            replacedInPlace = true
            return true
        }

        // Special case: "gi" + 'w' in Telex -> "giư" (giwx -> giữ, giwongf -> giường)!
        if isWLike && isTelex && slots.count == 2 &&
           slots[0].baseLower == "g" && !slots[0].isStrokedD &&
           slots[1].baseLower == "i" && slots[1].shape == .none && slots[1].tone == .none {
            slots.append(CharSlot(baseLower: "u", isUpper: isUpper, shape: .horn, origin: .standaloneW))
            return true
        }

        let vi = vowelNucleusIndices()
        if !vi.isEmpty && isContiguous(vi) &&
            hasValidInitial(before: vi[0], enforce: opt.spellCheck) &&
            hasValidCoda(after: vi.last!) {
            let vstr = String(vi.map { slots[$0].baseLower })

            if (isWLike || isHornKey) && (vstr == "uo" || vstr == "uoi" || vstr == "uou") {
                let i0 = vi[0], i1 = vi[1]
                let hasAfter = (i1 + 1) < slots.count
                if hasAfter {
                    if slots[i0].shape == .horn && slots[i1].shape == .horn {
                        slots[i0].shape = .none; slots[i1].shape = .none; undone = true
                    } else {
                        slots[i0].shape = .horn; slots[i1].shape = .horn
                    }
                } else {
                    if slots[i0].shape == .horn && slots[i1].shape == .none {
                        slots[i1].shape = .horn
                    } else if slots[i1].shape == .horn {
                        slots[i0].shape = .none; slots[i1].shape = .none; undone = true
                    } else {
                        slots[i1].shape = .horn
                    }
                }
                return true
            }

            if (isWLike || isHornKey) && (vstr == "ua" || vstr == "uu" || vstr == "oi" || vstr == "ui" || vstr == "o" || vstr == "u") {
                return toggleShape(at: vi[0], shape: .horn, isWKey: isWLike, undone: &undone, replacedInPlace: &replacedInPlace)
            }
            if (isWLike || isBreveKey) && vstr == "oa" {
                return toggleShape(at: vi[1], shape: .breve, isWKey: isWLike, undone: &undone, replacedInPlace: &replacedInPlace)
            }
            if (isWLike || isBreveKey) && vstr == "a" {
                return toggleShape(at: vi[0], shape: .breve, isWKey: isWLike, undone: &undone, replacedInPlace: &replacedInPlace)
            }
        }

        // Standalone 'w' -> 'ư' in full Telex / Telex+VNI only
        if isWLike && isTelex && vi.isEmpty {
            if slots.isEmpty || hasValidInitial(before: slots.count, enforce: true) {
                slots.append(CharSlot(baseLower: "u", isUpper: isUpper, shape: .horn, origin: .standaloneW))
                return true
            }
        }

        return false
    }

    private func toggleShape(at idx: Int, shape: RinVowelShape, isWKey: Bool, undone: inout Bool, replacedInPlace: inout Bool) -> Bool {
        if slots[idx].shape == shape {
            if isWKey && slots[idx].origin == .standaloneW && slots.count == 1 {
                slots[idx] = CharSlot(baseLower: "w", isUpper: slots[idx].isUpper)
                undone = true
                replacedInPlace = true
                return true
            }
            slots[idx].shape = .none
            slots[idx].origin = .normal
            undone = true
        } else {
            slots[idx].shape = shape
        }
        return true
    }

    private func tryPromoteUoHornOnContinuation() -> Bool {
        guard slots.count >= 3 && (undoneMask & Self.undoBreveHorn) == 0 else { return false }
        for i in 0..<(slots.count - 2) {
            if slots[i].baseLower == "u" && slots[i + 1].baseLower == "o" {
                let isQu = (i == 1 && slots[0].baseLower == "q")
                if isQu { continue }

                let uHornOnly = (slots[i].shape == .horn && slots[i + 1].shape == .none)
                let oHornOnly = (slots[i].shape == .none && slots[i + 1].shape == .horn)
                if !uHornOnly && !oHornOnly { continue }

                let afterIdx = i + 2
                let rem = slots.count - afterIdx
                let finStr = sliceConsonants(afterIdx..<slots.count)
                let validCont = (rem == 1 && (slots[afterIdx].baseLower == "i" || slots[afterIdx].baseLower == "u")) ||
                                (!finStr.isEmpty && Self.validFinals.contains(finStr))
                if validCont {
                    slots[i].shape = .horn
                    slots[i + 1].shape = .horn
                    return true
                }
            }
        }
        return false
    }

    private func tryApplyTone(_ newTone: RinToneMark, modern: Bool, free: Bool, spellCheck: Bool, toggledOff: inout Bool) -> Bool {
        let targetIdx = findToneTarget(modern: modern, spellCheck: spellCheck)
        guard targetIdx >= 0 else { return false }

        if !free {
            let vi = vowelNucleusIndices()
            if let lastV = vi.last, lastV < slots.count - 1 && (slots.count - 1 - lastV) > 2 {
                return false
            }
        }

        var existing: RinToneMark = .none
        for i in 0..<slots.count {
            if slots[i].tone != .none {
                existing = slots[i].tone
                slots[i].tone = .none
            }
        }
        if newTone == .none { return existing != .none }
        if existing == newTone {
            toggledOff = true
            return true
        }
        slots[targetIdx].tone = newTone
        return true
    }

    private func rebalanceTone(modern: Bool, spellCheck: Bool) -> Bool {
        var oldIdx = -1
        var curTone: RinToneMark = .none
        for i in 0..<slots.count {
            if slots[i].tone != .none {
                oldIdx = i; curTone = slots[i].tone; break
            }
        }
        guard curTone != .none else { return false }
        let newIdx = findToneTarget(modern: modern, spellCheck: spellCheck)
        guard newIdx >= 0 && newIdx != oldIdx else { return false }
        slots[oldIdx].tone = .none
        slots[newIdx].tone = curTone
        return true
    }

    private func findToneTarget(modern: Bool, spellCheck: Bool) -> Int {
        let vi = vowelNucleusIndices()
        guard !vi.isEmpty, isContiguous(vi),
              hasValidInitial(before: vi[0], enforce: spellCheck),
              hasValidCoda(after: vi.last!) else { return -1 }

        if vi.count == 1 { return vi[0] }
        var shaped = -1
        for idx in vi where slots[idx].shape != .none { shaped = idx }
        if shaped >= 0 { return shaped }
        if vi.count >= 3 { return vi[1] }

        let v0 = vi[0], v1 = vi[1]
        if v1 < slots.count - 1 { return v1 }
        let c0 = slots[v0].baseLower, c1 = slots[v1].baseLower
        if (c0 == "o" && (c1 == "a" || c1 == "e")) || (c0 == "u" && c1 == "y") {
            return modern ? v1 : v0
        }
        return v0
    }

    private func buildDiffResult(prevEncoded: String, encoding: RinEncoding) -> RinProcessResult {
        let newUni = renderCurrentUnicode()
        lastRenderedUnicode = newUni
        let newEnc = fastEncode(newUni, encoding)

        let prevArr = Array(prevEncoded)
        let newArr = Array(newEnc)
        var common = 0
        let minLen = min(prevArr.count, newArr.count)
        while common < minLen && prevArr[common] == newArr[common] { common += 1 }

        let backspaces = prevArr.count - common
        let replacement = String(newArr[common...])
        return RinProcessResult(handled: true, backspaceCount: backspaces, replacementText: replacement, currentWordUnicode: newUni)
    }

    private func fastEncode(_ text: String, _ encoding: RinEncoding) -> String {
        if encoding == .unicode || text.isEmpty { return text }
        return RinEncodingConverter.fromUnicode(text, to: encoding)
    }

    private func renderCurrentUnicode() -> String {
        if slots.isEmpty { return "" }
        return String(slots.map { $0.renderUnicode() })
    }

    private func getTone(for lower: Character, method: RinInputMethod) -> RinToneMark? {
        switch method {
        case .telex, .simpleTelex1, .simpleTelex2:
            switch lower {
            case "s": return .acute
            case "f": return .grave
            case "r": return .hookAbove
            case "x": return .tilde
            case "j": return .dotBelow
            case "z": return RinToneMark.none
            default: return nil
            }
        case .vni:
            switch lower {
            case "1": return .acute
            case "2": return .grave
            case "3": return .hookAbove
            case "4": return .tilde
            case "5": return .dotBelow
            case "0": return RinToneMark.none
            default: return nil
            }
        case .viqr:
            switch lower {
            case "'": return .acute
            case "`": return .grave
            case "?": return .hookAbove
            case "~": return .tilde
            case ".": return .dotBelow
            default: return nil
            }
        case .telexVni:
            switch lower {
            case "s", "1": return .acute
            case "f", "2": return .grave
            case "r", "3": return .hookAbove
            case "x", "4": return .tilde
            case "j", "5": return .dotBelow
            case "z", "0": return RinToneMark.none
            default: return nil
            }
        }
    }

    private func isStrokeDTrigger(_ lower: Character, method: RinInputMethod) -> Bool {
        switch method {
        case .telex, .simpleTelex1, .simpleTelex2, .viqr: return lower == "d"
        case .vni: return lower == "9"
        case .telexVni: return lower == "d" || lower == "9"
        }
    }

    private func toneUndoFlag(_ t: RinToneMark) -> UInt32 {
        switch t {
        case .acute: return Self.undoToneAcute
        case .grave: return Self.undoToneGrave
        case .hookAbove: return Self.undoToneHook
        case .tilde: return Self.undoToneTilde
        case .dotBelow: return Self.undoToneDot
        case .none: return 0
        }
    }

    private static func isVowel(_ c: Character) -> Bool {
        c == "a" || c == "e" || c == "i" || c == "o" || c == "u" || c == "y"
    }

    private static func vowelBaseIndex(_ c: Character) -> Int {
        switch c {
        case "a": return 0
        case "e": return 1
        case "i": return 2
        case "o": return 3
        case "u": return 4
        case "y": return 5
        default: return -1
        }
    }

    private static func composeVowel(_ base: Character, _ shape: RinVowelShape, _ tone: RinToneMark) -> Character {
        let vi = vowelBaseIndex(base)
        if vi < 0 { return base }
        let ch = fastComposeTable[vi * 24 + Int(shape.rawValue) * 6 + Int(tone.rawValue)]
        return ch != "\0" ? ch : base
    }
}
