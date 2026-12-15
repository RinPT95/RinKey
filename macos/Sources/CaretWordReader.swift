import Foundation
#if canImport(ApplicationServices)
import ApplicationServices
#endif

/// Background macOS Accessibility caret word reader for Retroactive Accenting (zero hook latency).
public final class RinMacCaretWordReader {
#if canImport(ApplicationServices)
    public static func readWordBeforeCaret() -> String? {
        guard AXIsProcessTrusted() else { return nil }
        let sysWide = AXUIElementCreateSystemWide()
        var focusedObj: CFTypeRef?
        guard AXUIElementCopyAttributeValue(sysWide, kAXFocusedUIElementAttribute as CFString, &focusedObj) == .success,
              let elem = focusedObj,
              CFGetTypeID(elem) == AXUIElementGetTypeID() else { return nil }

        let axElem = elem as! AXUIElement

        // Strictly allow only genuine editable text inputs (AXTextField / AXTextArea / AXComboBox) —
        // never read static chat rows, conversation titles, buttons, or read-only web areas!
        var roleObj: CFTypeRef?
        guard AXUIElementCopyAttributeValue(axElem, kAXRoleAttribute as CFString, &roleObj) == .success,
              let role = roleObj as? String,
              (role == (kAXTextFieldRole as String) || role == (kAXTextAreaRole as String) || role == (kAXComboBoxRole as String)) else {
            return nil
        }

        var rangeObj: CFTypeRef?
        guard AXUIElementCopyAttributeValue(axElem, kAXSelectedTextRangeAttribute as CFString, &rangeObj) == .success,
              let rangeVal = rangeObj,
              CFGetTypeID(rangeVal) == AXValueGetTypeID() else { return nil }

        var cfRange = CFRange(location: 0, length: 0)
        guard AXValueGetValue(rangeVal as! AXValue, .cfRange, &cfRange),
              cfRange.length == 0, cfRange.location > 0 else { return nil }

        var valObj: CFTypeRef?
        guard AXUIElementCopyAttributeValue(axElem, kAXValueAttribute as CFString, &valObj) == .success,
              let fullText = valObj as? String, !fullText.isEmpty else { return nil }

        let utf16 = fullText.utf16
        let caretLoc = cfRange.location
        guard caretLoc <= utf16.count else { return nil }

        // Ensure caret is NOT in the middle of a word
        if caretLoc < utf16.count {
            let afterIdx = utf16.index(utf16.startIndex, offsetBy: caretLoc)
            if let scalar = UnicodeScalar(utf16[afterIdx]), Character(scalar).isLetter {
                return nil
            }
        }

        let startLoc = max(0, caretLoc - 14)
        let sIdx = utf16.index(utf16.startIndex, offsetBy: startLoc)
        let eIdx = utf16.index(utf16.startIndex, offsetBy: caretLoc)
        guard let sub = String(utf16[sIdx..<eIdx]) else { return nil }

        let singleLine = sub.components(separatedBy: CharacterSet.newlines).last ?? sub
        return extractTrailingWord(singleLine)
    }
#endif

    public static func shouldSkipCrossProcessAxProbe(bundleId: String, appName: String) -> Bool {
        let b = bundleId.lowercased()
        let a = appName.lowercased()
        let skipPrefixes = [
            "me.zalo", "com.vng.zalo", "com.facebook.archon", "facebook.messenger",
            "net.whatsapp", "ru.keepcoder.telegram", "org.telegram", "com.hnc.discord",
            "com.tinyspeck.slackmacgap", "com.microsoft.teams", "com.google.chrome",
            "com.apple.safari", "com.microsoft.edgemac", "com.brave.browser", "org.mozilla.firefox",
            "company.thebrowser.browser", "com.operasoftware", "com.vivaldi", "com.microsoft.vscode"
        ]
        for p in skipPrefixes where b.hasPrefix(p) { return true }
        let skipNames = ["zalo", "messenger", "whatsapp", "telegram", "discord", "slack", "safari", "google chrome", "firefox", "microsoft edge", "brave browser"]
        for n in skipNames where a.contains(n) { return true }
        return false
    }

    public static func extractTrailingWord(_ text: String) -> String? {
        guard let last = text.last, last.isLetter else { return nil }
        let chars = Array(text)
        var start = chars.count - 1
        while start > 0 && chars[start - 1].isLetter {
            start -= 1
        }
        if start > 0 {
            let prev = chars[start - 1]
            let allowedPunct: Set<Character> = ["(", "[", "{", "\"", "'", "\u{201C}", "\u{2018}", "-", "\u{2014}"]
            if !prev.isWhitespace && !allowedPunct.contains(prev) {
                return nil
            }
        }
        let len = chars.count - start
        guard len >= 1 && len <= 12 else { return nil }
        return String(chars[start..<chars.count])
    }
}
