import Foundation

public final class RinMacSelfTestRunner {
    public static func runAll() -> (allPassed: Bool, passed: Int, total: Int, report: String) {
        var passed = 0
        var total = 0
        var failures: [String] = []

        func check(_ label: String, _ expected: String, _ actual: String) {
            total += 1
            if expected == actual {
                passed += 1
            } else {
                failures.append("[FAIL] \(label): expected '\(expected)', got '\(actual)'")
            }
        }

        func typeWord(_ keys: String, method: RinInputMethod = .telex, modern: Bool = true) -> String {
            let eng = RinVietnameseEngine()
            let opt = RinEngineOptions(inputMethod: method, encoding: .unicode, modernTonePlacement: modern, spellCheck: true, autoCapitalizeSentence: false)
            for ch in keys { _ = eng.processChar(ch, options: opt) }
            return eng.currentUnicodeWord
        }

        // 1. Telex Phonology & Post-Word Diacritics
        let telexCases: [(String, String)] = [
            ("suawr", "sửa"), ("suarw", "sửa"), ("suwar", "sửa"),
            ("luuw", "lưu"), ("tuurw", "tửu"), ("huuxw", "hữu"),
            ("duongfwd", "đường"), ("duocjwd", "được"), ("nguoifw", "người"),
            ("ruoujw", "rượu"), ("nguyenxe", "nguyễn"), ("khuyense", "khuyến"),
            ("hoacjw", "hoặc"), ("quanjw", "quặn"), ("quocso", "quốc"),
            ("khuayas", "khuấy"), ("khuaysa", "khuấy"), ("nguayas", "nguấy"),
            ("giuawx", "giữa"), ("giuongwf", "giường"), ("giengse", "giếng"),
            ("buoior", "buổi"), ("thuese", "thuế"), ("chuotjo", "chuột")
        ]
        for (inp, exp) in telexCases { check("Telex(\(inp))", exp, typeWord(inp)) }

        // 2. Double/Triple Key Undo & English Protection
        let undoCases: [(String, String)] = [
            ("w", "ư"), ("W", "Ư"), ("ww", "w"), ("WW", "W"), ("Ww", "W"), ("www", "ww"),
            ("tww", "tw"), ("trww", "trw"), ("fw", "fw"), ("jw", "jw"),
            ("[", "ơ"), ("[[", "["), ("]", "ư"), ("]]", "]"),
            ("aa", "â"), ("aaa", "aa"), ("aaaa", "aaa"),
            ("ee", "ê"), ("eee", "ee"), ("oo", "ô"), ("ooo", "oo"),
            ("dd", "đ"), ("ddd", "dd"), ("ass", "as"), ("asss", "ass"),
            ("aww", "aw"), ("uww", "uw"), ("add", "add"), ("odd", "odd"),
            ("wwindows", "windows"), ("wword", "word"), ("facebook", "facebook")
        ]
        for (inp, exp) in undoCases { check("Undo(\(inp))", exp, typeWord(inp)) }

        // 3. VNI Mode
        let vniCases: [(String, String)] = [
            ("sua73", "sửa"), ("sua37", "sửa"), ("duong729", "đường"),
            ("nguyen64", "nguyễn"), ("hoac85", "hoặc"), ("a11", "a1"), ("d99", "d9")
        ]
        for (inp, exp) in vniCases { check("VNI(\(inp))", exp, typeWord(inp, method: .vni)) }

        // 4. Retroactive Accenting
        let retroCases: [(String, String, String)] = [
            ("sua", "wr", "sửa"), ("di", "d", "đi"), ("hoc", "j", "học"),
            ("duong", "wfd", "đường"), ("bán", "f", "bàn"), ("bán", "z", "ban")
        ]
        for (existing, keys, exp) in retroCases {
            let eng = RinVietnameseEngine()
            eng.loadExistingWord(existing)
            let opt = RinEngineOptions(inputMethod: .telex, encoding: .unicode, modernTonePlacement: true, spellCheck: true, autoCapitalizeSentence: false)
            for ch in keys { _ = eng.processChar(ch, options: opt) }
            check("Retro(\(existing)+\(keys))", exp, eng.currentUnicodeWord)
        }

        // 4b. ALL-CAPS & Mixed-Case Diacritics
        let capsCases: [(String, String)] = [
            ("SUAWR", "SỬA"), ("SUARW", "SỬA"), ("VIETEJ", "VIỆT"), ("DUONGFWD", "ĐƯỜNG"),
            ("NGUYENXE", "NGUYỄN"), ("KHUAYAS", "KHUẤY"), ("QUOCSO", "QUỐC"),
            ("Hoacjw", "Hoặc"), ("Truongwf", "Trường"), ("LuU", "LuU")
        ]
        for (inp, exp) in capsCases { check("Caps(\(inp))", exp, typeWord(inp)) }

        // 5. Encoding Round-Trip
        let sample = "Cộng hòa xã hội chủ nghĩa Việt Nam"
        for enc in [RinEncoding.vniWindows, RinEncoding.tcvn3Abc, RinEncoding.viqr] {
            let encoded = RinEncodingConverter.fromUnicode(sample, to: enc)
            let decoded = RinEncodingConverter.toUnicode(encoded, from: enc)
            if enc == .tcvn3Abc {
                check("Encoding(\(enc.displayName))", sample.lowercased(), decoded.lowercased())
            } else {
                check("Encoding(\(enc.displayName))", sample, decoded)
            }
        }

        var report = "=== RINKEY macOS v\(RinSystemMacService.version) SELF-TEST ===\n"
        report += "Kết quả: \(passed)/\(total) bài kiểm tra ĐẠT (\(failures.isEmpty ? "100% PASS" : "\(failures.count) FAILED"))\n"
        if !failures.isEmpty {
            report += "\n" + failures.joined(separator: "\n") + "\n"
        }
        return (failures.isEmpty, passed, total, report)
    }
}
