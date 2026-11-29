import Foundation
import Cocoa

public final class RinEncodingConverter {
    public static let unicodeChars: [Character] = [
        "à","á","ả","ã","ạ","ă","ằ","ắ","ẳ","ẵ","ặ","â","ầ","ấ","ẩ","ẫ","ậ",
        "è","é","ẻ","ẽ","ẹ","ê","ề","ế","ể","ễ","ệ",
        "ì","í","ỉ","ĩ","ị",
        "ò","ó","ỏ","õ","ọ","ô","ồ","ố","ổ","ỗ","ộ","ơ","ờ","ớ","ở","ỡ","ợ",
        "ù","ú","ủ","ũ","ụ","ư","ừ","ứ","ử","ữ","ự",
        "ỳ","ý","ỷ","ỹ","ỵ","đ",
        "À","Á","Ả","Ã","Ạ","Ă","Ằ","Ắ","Ẳ","Ẵ","Ặ","Â","Ầ","Ấ","Ẩ","Ẫ","Ậ",
        "È","É","Ẻ","Ẽ","Ẹ","Ê","Ề","Ế","Ể","Ễ","Ệ",
        "Ì","Í","Ỉ","Ĩ","Ị",
        "Ò","Ó","Ỏ","Õ","Ọ","Ô","Ồ","Ố","Ổ","Ỗ","Ộ","Ơ","Ờ","Ớ","Ở","Ỡ","Ợ",
        "Ù","Ú","Ủ","Ũ","Ụ","Ư","Ừ","Ứ","Ử","Ữ","Ự",
        "Ỳ","Ý","Ỷ","Ỹ","Ỵ","Đ"
    ]

    private static let vniWindowsTable: [String] = [
        "aø","aù","aû","aõ","aï","aê","aè","aé","aú","aü","aë","aâ","aà","aá","aå","aã","aä",
        "eø","eù","eû","eõ","eï","eâ","eà","eá","eå","eã","eä",
        "ì","í","æ","ó","ò",
        "oø","où","oû","oõ","oï","oâ","oà","oá","oå","oã","oä","ô","ôø","ôù","ôû","ôõ","ôï",
        "uø","uù","uû","uõ","uï","ö","öø","öù","öû","öõ","öï",
        "yø","yù","yû","yõ","î","ñ",
        "AØ","AÙ","AÛ","AÕ","AÏ","AÊ","AÈ","AÉ","AÚ","AÜ","AË","AÂ","AÀ","AÁ","AÅ","AÃ","AÄ",
        "EØ","EÙ","EÛ","EÕ","EÏ","EÂ","EÀ","EÁ","EÅ","EÃ","EÄ",
        "Ì","Í","Æ","Ó","Ò",
        "OØ","OÙ","OÛ","OÕ","OÏ","OÂ","OÀ","OÁ","OÅ","OÃ","OÄ","Ô","ÔØ","ÔÙ","ÔÛ","ÔÕ","ÔÏ",
        "UØ","UÙ","UÛ","UÕ","UÏ","Ö","ÖØ","ÖÙ","ÖÛ","ÖÕ","ÖÏ",
        "YØ","YÙ","YÛ","YÕ","Î","Ñ"
    ]

    private static let tcvn3Table: [String] = [
        "µ","¸","¶","·","¹","¨","»","¾","¼","½","Æ","©","Ç","Ê","È","É","Ë",
        "Ì","Ð","Î","Ï","Ñ","ª","Ò","Õ","Ó","Ô","Ö",
        "×","Ý","Ø","Ü","Þ",
        "ß","ã","á","â","ä","«","å","è","æ","ç","é","¬","ê","í","ë","ì","î",
        "ï","ó","ñ","ò","ô","\u{00AD}","õ","ø","ö","÷","ù",
        "ú","ý","û","ü","þ","®",
        "µ","¸","¶","·","¹","¡","»","¾","¼","½","Æ","¢","Ç","Ê","È","É","Ë",
        "Ì","Ð","Î","Ï","Ñ","£","Ò","Õ","Ó","Ô","Ö",
        "×","Ý","Ø","Ü","Þ",
        "ß","ã","á","â","ä","¤","å","è","æ","ç","é","¥","ê","í","ë","ì","î",
        "ï","ó","ñ","ò","ô","¦","õ","ø","ö","÷","ù",
        "ú","ý","û","ü","þ","§"
    ]

    private static let viqrTable: [String] = [
        "a`","a'","a?","a~","a.","a(","a(`","a('","a(?","a(~","a(.","a^","a^`","a^'","a^?","a^~","a^.",
        "e`","e'","e?","e~","e.","e^","e^`","e^'","e^?","e^~","e^.",
        "i`","i'","i?","i~","i.",
        "o`","o'","o?","o~","o.","o^","o^`","o^'","o^?","o^~","o^.","o+","o+`","o+'","o+?","o+~","o+.",
        "u`","u'","u?","u~","u.","u+","u+`","u+'","u+?","u+~","u+.",
        "y`","y'","y?","y~","y.","dd",
        "A`","A'","A?","A~","A.","A(","A(`","A('","A(?","A(~","A(.","A^","A^`","A^'","A^?","A^~","A^.",
        "E`","E'","E?","E~","E.","E^","E^`","E^'","E^?","E^~","E^.",
        "I`","I'","I?","I~","I.",
        "O`","O'","O?","O~","O.","O^","O^`","O^'","O^?","O^~","O^.","O+","O+`","O+'","O+?","O+~","O+.",
        "U`","U'","U?","U~","U.","U+","U+`","U+'","U+?","U+~","U+.",
        "Y`","Y'","Y?","Y~","Y.","DD"
    ]

    private static let unicodeIndex: [Character: Int] = {
        var map = [Character: Int](minimumCapacity: unicodeChars.count)
        for (i, ch) in unicodeChars.enumerated() { map[ch] = i }
        return map
    }()

    private static let vniReverse: [(String, String)] = buildReverse(vniWindowsTable)
    private static let tcvnReverse: [(String, String)] = buildReverse(tcvn3Table)
    private static let viqrReverse: [(String, String)] = buildReverse(viqrTable)

    private static func buildReverse(_ table: [String]) -> [(String, String)] {
        var seen = Set<String>()
        var pairs: [(String, String)] = []
        for i in 0..<table.count {
            if seen.insert(table[i]).inserted {
                pairs.append((table[i], String(unicodeChars[i])))
            }
        }
        return pairs.sorted { $0.0.count > $1.0.count }
    }

    public static func fromUnicode(_ text: String, to target: RinEncoding) -> String {
        if text.isEmpty { return text }
        let nfc = text.precomposedStringWithCanonicalMapping
        switch target {
        case .unicode: return nfc
        case .unicodeCompound: return nfc.decomposedStringWithCanonicalMapping
        case .vniWindows: return mapFromTable(nfc, table: vniWindowsTable)
        case .tcvn3Abc: return mapFromTable(nfc, table: tcvn3Table)
        case .viqr: return mapFromTable(nfc, table: viqrTable)
        }
    }

    public static func toUnicode(_ text: String, from source: RinEncoding) -> String {
        if text.isEmpty { return text }
        switch source {
        case .unicode, .unicodeCompound:
            return text.precomposedStringWithCanonicalMapping
        case .vniWindows:
            return reverseMap(text, pairs: vniReverse)
        case .tcvn3Abc:
            return reverseMap(text, pairs: tcvnReverse)
        case .viqr:
            return reverseMap(text, pairs: viqrReverse)
        }
    }

    public static func convert(_ text: String, from source: RinEncoding, to target: RinEncoding) -> String {
        if text.isEmpty || source == target { return text }
        return fromUnicode(toUnicode(text, from: source), to: target)
    }

    public static func removeAccents(_ text: String) -> String {
        let stripped = text.folding(options: .diacriticInsensitive, locale: Locale(identifier: "vi_VN"))
        return stripped.replacingOccurrences(of: "đ", with: "d").replacingOccurrences(of: "Đ", with: "D")
    }

    public static func convertPasteboard(from source: RinEncoding, to target: RinEncoding, removeDiacritics: Bool = false) -> Bool {
        let pb = NSPasteboard.general
        guard let str = pb.string(forType: .string), !str.isEmpty else { return false }
        var out = convert(str, from: source, to: target)
        if removeDiacritics { out = removeAccents(out) }
        pb.clearContents()
        return pb.setString(out, forType: .string)
    }

    private static func mapFromTable(_ nfc: String, table: [String]) -> String {
        var result = ""
        result.reserveCapacity(nfc.count + 8)
        for ch in nfc {
            if let idx = unicodeIndex[ch] {
                result.append(table[idx])
            } else {
                result.append(ch)
            }
        }
        return result
    }

    private static func reverseMap(_ input: String, pairs: [(String, String)]) -> String {
        var out = ""
        var idx = input.startIndex
        while idx < input.endIndex {
            var matched = false
            for (tok, uni) in pairs {
                if input[idx...].hasPrefix(tok) {
                    out.append(uni)
                    idx = input.index(idx, offsetBy: tok.count)
                    matched = true
                    break
                }
            }
            if !matched {
                out.append(input[idx])
                idx = input.index(after: idx)
            }
        }
        return out
    }
}
