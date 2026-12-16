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
            let opt = RinEngineOptions(inputMethod: method, encoding: .unicode, modernTonePlacement: modern, freeTonePlacement: true, spellCheck: true, autoCapitalizeSentence: false)
            for ch in keys { _ = eng.processChar(ch, options: opt) }
            return eng.currentUnicodeWord
        }

        func typeAndRestoreIfInvalid(_ keys: String) -> String {
            let eng = RinVietnameseEngine()
            let opt = RinEngineOptions(inputMethod: .telex, encoding: .unicode, modernTonePlacement: true, freeTonePlacement: true, spellCheck: true, autoCapitalizeSentence: false)
            for ch in keys { _ = eng.processChar(ch, options: opt) }
            if !eng.isCurrentWordValidVietnamese() {
                let res = eng.restoreCurrentWordToRaw(encoding: .unicode)
                if res.handled { return eng.currentUnicodeWord }
            }
            return eng.currentUnicodeWord
        }

        // 1. Telex Phonology, Post-Word Diacritics, Bidirectional ươ & gi+w
        let telexCases: [(String, String)] = [
            ("suawr", "sửa"), ("suarw", "sửa"), ("suwar", "sửa"), ("swar", "sửa"),
            ("luuw", "lưu"), ("tuurw", "tửu"), ("huuxw", "hữu"),
            ("duongfwd", "đường"), ("duocjwd", "được"), ("nguoifw", "người"),
            ("nuwocs", "nước"), ("nuwsoc", "nước"), ("dduwocj", "được"),
            ("nguwoif", "người"), ("trwongf", "trường"), ("huwou", "hươu"), ("ruwouj", "rượu"),
            ("ruoujw", "rượu"), ("nguyenxe", "nguyễn"), ("khuyense", "khuyến"), ("quyetes", "quyết"),
            ("hoacjw", "hoặc"), ("quanjw", "quặn"), ("quocso", "quốc"),
            ("khuayas", "khuấy"), ("khuaysa", "khuấy"), ("nguayas", "nguấy"),
            ("giuawx", "giữa"), ("giwx", "giữ"), ("giwf", "giừ"), ("giwa", "giưa"),
            ("giwongf", "giường"), ("giuongwf", "giường"), ("giengse", "giếng"),
            ("gifa", "già"), ("ngoeof", "ngoèo"), ("khuyur", "khuỷu"), ("duwocj", "dược"),
            ("buoior", "buổi"), ("thuese", "thuế"), ("chuotjo", "chuột"),
            ("thuowr", "thuở"), ("huow", "huơ"), ("quowr", "quở"),
            ("buongwo", "buông"), ("n][cs", "nước"), ("t[s", "tớ"), ("nh]f", "nhừ")
        ]
        for (inp, exp) in telexCases { check("Telex(\(inp))", exp, typeWord(inp)) }

        // 1b. Classic vs Modern Tone Placement & SimpleTelex / Telex+VNI
        check("ModernTone(hoa+f)", "hoà", typeWord("hoaf", modern: true))
        check("ClassicTone(hoa+f)", "hòa", typeWord("hoaf", modern: false))
        check("ModernTone(thuy+r)", "thuỷ", typeWord("thuyr", modern: true))
        check("ClassicTone(thuy+r)", "thủy", typeWord("thuyr", modern: false))
        check("QuyToneAlwaysY(quy+s)", "quý", typeWord("quys", modern: false))
        check("SimpleTelex1(w->w)", "w", typeWord("w", method: .simpleTelex1))
        check("SimpleTelex1(tuw->tư)", "tư", typeWord("tuw", method: .simpleTelex1))
        check("TelexVni(dduong7f)", "đường", typeWord("dduong7f", method: .telexVni))

        // 2. Double/Triple Key Undo, Code Bracket Safety & English Auto-Restore
        let undoCases: [(String, String)] = [
            ("w", "ư"), ("W", "Ư"), ("ww", "w"), ("WW", "W"), ("Ww", "W"), ("www", "ww"),
            ("tww", "tw"), ("trww", "trw"), ("giww", "giw"), ("fw", "fw"), ("jw", "jw"),
            ("[", "ơ"), ("[[", "["), ("]", "ư"), ("]]", "]"),
            ("aa", "â"), ("aaa", "aa"), ("aaaa", "aaa"),
            ("ee", "ê"), ("eee", "ee"), ("oo", "ô"), ("ooo", "oo"),
            ("dd", "đ"), ("ddd", "dd"), ("ass", "as"), ("asss", "ass"),
            ("aww", "aw"), ("uww", "uw"), ("add", "add"), ("odd", "odd"),
            ("wwindows", "windows"), ("wword", "word"), ("facebook", "facebook")
        ]
        for (inp, exp) in undoCases { check("Undo(\(inp))", exp, typeWord(inp)) }

        // Code expression protection: arr[0] & list[i]
        do {
            let opt = RinEngineOptions(inputMethod: .telex, encoding: .unicode, modernTonePlacement: true, freeTonePlacement: true, spellCheck: true, autoCapitalizeSentence: false)
            let eng1 = RinVietnameseEngine()
            for ch in "arr" { _ = eng1.processChar(ch, options: opt) }
            let br1 = eng1.processChar("[", options: opt)
            check("CodeBracket(arr[)", "false", br1.handled ? "true" : "false")

            let eng2 = RinVietnameseEngine()
            for ch in "list" { _ = eng2.processChar(ch, options: opt) }
            let br2 = eng2.processChar("[", options: opt)
            check("CodeBracket(list[)", "false", br2.handled ? "true" : "false")
        }

        // Smart English Phonotactic Auto-Restore
        for enWord in ["win", "wit", "wim", "window", "with", "law", "raw", "saw", "paw", "teams", "beans", "trains", "coins", "pains"] {
            check("EnglishRestore(\(enWord))", enWord, typeAndRestoreIfInvalid(enWord))
        }

        // 3. VNI & VIQR Modes
        let vniCases: [(String, String)] = [
            ("sua73", "sửa"), ("sua37", "sửa"), ("duong729", "đường"),
            ("nguyen64", "nguyễn"), ("hoac85", "hoặc"), ("a11", "a1"), ("d99", "d9")
        ]
        for (inp, exp) in vniCases { check("VNI(\(inp))", exp, typeWord(inp, method: .vni)) }

        let viqrCases: [(String, String)] = [
            ("a(", "ă"), ("a('", "ắ"), ("ddu+o+`ng", "đường"), ("Vie^.t", "Việt"), ("nu+o+'c", "nước")
        ]
        for (inp, exp) in viqrCases { check("VIQR(\(inp))", exp, typeWord(inp, method: .viqr)) }

        // 4. Retroactive Accenting & Backspace Ghost-Key Clearance
        let retroCases: [(String, String, String)] = [
            ("sua", "wr", "sửa"), ("di", "d", "đi"), ("hoc", "j", "học"),
            ("duong", "wfd", "đường"), ("bán", "f", "bàn"), ("bán", "z", "ban")
        ]
        for (existing, keys, exp) in retroCases {
            let eng = RinVietnameseEngine()
            eng.loadExistingWord(existing)
            let opt = RinEngineOptions(inputMethod: .telex, encoding: .unicode, modernTonePlacement: true, freeTonePlacement: true, spellCheck: true, autoCapitalizeSentence: false)
            for ch in keys { _ = eng.processChar(ch, options: opt) }
            check("Retro(\(existing)+\(keys))", exp, eng.currentUnicodeWord)
        }

        do {
            let eng = RinVietnameseEngine()
            let opt = RinEngineOptions(inputMethod: .telex, encoding: .unicode, modernTonePlacement: true, freeTonePlacement: true, spellCheck: true, autoCapitalizeSentence: false)
            for ch in "vieetj" { _ = eng.processChar(ch, options: opt) }
            for _ in 0..<4 { eng.processBackspace() }
            check("BackspaceClearRaw(vieetj->empty)", "", eng.currentRawWord)
        }

        // 5. ALL-CAPS & Mixed-Case Diacritics
        let capsCases: [(String, String)] = [
            ("SUAWR", "SỬA"), ("SUARW", "SỬA"), ("VIETEJ", "VIỆT"), ("DUONGFWD", "ĐƯỜNG"),
            ("NGUYENXE", "NGUYỄN"), ("KHUAYAS", "KHUẤY"), ("QUOCSO", "QUỐC"),
            ("Hoacjw", "Hoặc"), ("Truongwf", "Trường"), ("LuU", "LuU")
        ]
        for (inp, exp) in capsCases { check("Caps(\(inp))", exp, typeWord(inp)) }

        // 5b. v2.8.4: Free-style stroke-D for abbreviations (QĐ typed fast), undo & English protection
        let strokeCases: [(String, String)] = [
            ("QDD", "QĐ"), ("qdd", "qđ"), ("QDDD", "QDD"), ("QdD", "QĐ"), ("Qdd", "Qđ"),
            ("BDDS", "BĐS"), ("HDDND", "HĐND"), ("PGDD", "PGĐ"), ("NDD", "NĐ"), ("CDDT", "CĐT"),
            ("DD", "Đ"), ("dd", "đ"), ("ddd", "dd"),
            ("add", "add"), ("odd", "odd"), ("reddit", "reddit"),
            ("hidden", "hidden"), ("middle", "middle"), ("buddy", "buddy"),
            ("duongfwd", "đường"), ("dduowngf", "đường"), ("ddi", "đi")
        ]
        for (inp, exp) in strokeCases { check("StrokeD(\(inp))", exp, typeWord(inp)) }
        check("StrokeD_VNI(qd9)", "qđ", typeWord("qd9", method: .vni))
        check("StrokeD_VNI(QD9)", "QĐ", typeWord("QD9", method: .vni))
        check("StrokeD_VNI(bds9)", "bđs", typeWord("bds9", method: .vni))
        check("StrokeD_VNI(qd99)", "qd9", typeWord("qd99", method: .vni))
        for w in ["Model9", "iPad9", "Redmi9", "Android9"] {
            let out = typeWord(w, method: .vni)
            check("NoStrokeAfterVowel_VNI(\(w))", "false", (out.contains("đ") || out.contains("Đ")) ? "true" : "false")
        }
        for w in ["wedding", "wedd", "padding", "address"] {
            let out = typeWord(w)
            check("NoStrokeAfterVowel_Telex(\(w))", "false", (out.contains("đ") || out.contains("Đ")) ? "true" : "false")
        }
        for abbr in ["QDD", "BDDS", "HDDND", "PGDD", "qdd"] {
            check("AbbrevNotRestored(\(abbr))", typeWord(abbr), typeAndRestoreIfInvalid(abbr))
        }

        // 6. Encoding Round-Trip
        let sample = "Cộng hòa xã hội chủ nghĩa Việt Nam"
        for enc in [RinEncoding.vniWindows, RinEncoding.tcvn3Abc, RinEncoding.viqr, RinEncoding.unicodeCompound] {
            let encoded = RinEncodingConverter.fromUnicode(sample, to: enc)
            let decoded = RinEncodingConverter.toUnicode(encoded, from: enc)
            if enc == .tcvn3Abc {
                check("Encoding(\(enc.displayName))", sample.lowercased(), decoded.lowercased())
            } else {
                check("Encoding(\(enc.displayName))", sample, decoded)
            }
        }

        // 7. v2.8.5: Zalo / Messenger / Browser AX Caret Probe Guard & Word Boundary Safety
        check("SkipAx_Zalo", "true", RinMacCaretWordReader.shouldSkipCrossProcessAxProbe(bundleId: "me.zalo.mac", appName: "Zalo") ? "true" : "false")
        check("SkipAx_Messenger", "true", RinMacCaretWordReader.shouldSkipCrossProcessAxProbe(bundleId: "com.facebook.archon", appName: "Messenger") ? "true" : "false")
        check("SkipAx_Chrome", "true", RinMacCaretWordReader.shouldSkipCrossProcessAxProbe(bundleId: "com.google.Chrome", appName: "Google Chrome") ? "true" : "false")
        check("SkipAx_Safari", "true", RinMacCaretWordReader.shouldSkipCrossProcessAxProbe(bundleId: "com.apple.Safari", appName: "Safari") ? "true" : "false")
        check("AllowAx_TextEdit", "false", RinMacCaretWordReader.shouldSkipCrossProcessAxProbe(bundleId: "com.apple.TextEdit", appName: "TextEdit") ? "true" : "false")
        check("ExtractWord_Plain", "chao", RinMacCaretWordReader.extractTrailingWord("xin chao") ?? "<null>")
        check("ExtractWord_RejectUrl", "<null>", RinMacCaretWordReader.extractTrailingWord("google.com") ?? "<null>")

        var report = "=== RINKEY macOS v\(RinSystemMacService.version) SELF-TEST ===\n"
        report += "Kết quả: \(passed)/\(total) bài kiểm tra ĐẠT (\(failures.isEmpty ? "100% PASS" : "\(failures.count) FAILED"))\n"
        if !failures.isEmpty {
            report += "\n" + failures.joined(separator: "\n") + "\n"
        }
        return (failures.isEmpty, passed, total, report)
    }
}
