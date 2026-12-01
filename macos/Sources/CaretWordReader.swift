import Foundation
import ApplicationServices

/// Background macOS Accessibility caret word reader for Retroactive Accenting (zero hook latency).
public final class RinMacCaretWordReader {
    public static func readWordBeforeCaret() -> String? {
        guard AXIsProcessTrusted() else { return nil }
        let sysWide = AXUIElementCreateSystemWide()
        var focusedObj: CFTypeRef?
        guard AXUIElementCopyAttributeValue(sysWide, kAXFocusedUIElementAttribute as CFString, &focusedObj) == .success,
              let elem = focusedObj else { return nil }

        let axElem = elem as! AXUIElement

        var rangeObj: CFTypeRef?
        guard AXUIElementCopyAttributeValue(axElem, kAXSelectedTextRangeAttribute as CFString, &rangeObj) == .success,
              let rangeVal = rangeObj else { return nil }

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

        return extractTrailingWord(sub)
    }

    private static func extractTrailingWord(_ text: String) -> String? {
        guard let last = text.last, last.isLetter else { return nil }
        let chars = Array(text)
        var start = chars.count - 1
        while start > 0 && chars[start - 1].isLetter {
            start -= 1
        }
        let len = chars.count - start
        guard len >= 1 && len <= 12 else { return nil }
        return String(chars[start..<chars.count])
    }
}
