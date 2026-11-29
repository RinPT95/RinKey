using System;
using System.Collections.Generic;
using System.Text;
using RinKey.Models;

namespace RinKey.Core;

public static class SelfTestRunner
{
    public static (bool AllPassed, int Passed, int Total, string Report) RunAll()
    {
        var sb = new StringBuilder();
        int passed = 0;
        int total = 0;
        var failures = new List<string>();

        void Check(string label, string expected, string actual)
        {
            total++;
            if (expected == actual) passed++;
            else failures.Add($"[FAIL] {label}: expected '{expected}', got '{actual}'");
        }

        string TypeWord(string keys, InputMethodType method = InputMethodType.Telex, bool modern = true)
        {
            var eng = new VietnameseEngine();
            var opt = new EngineOptions(method, CharacterEncodingType.Unicode, modern, true, true, false, new CustomKeyMap());
            foreach (char c in keys) eng.ProcessChar(c, in opt);
            return eng.CurrentUnicodeWord;
        }

        // 1. Core Vietnamese Phonology & Post-Word Diacritics (Telex)
        var telexCases = new (string In, string Out)[]
        {
            ("suawr", "sửa"), ("suarw", "sửa"), ("suwar", "sửa"),
            ("luuw", "lưu"), ("tuurw", "tửu"), ("huuxw", "hữu"),
            ("duongfwd", "đường"), ("duocjwd", "được"), ("nguoifw", "người"),
            ("ruoujw", "rượu"), ("nguyenxe", "nguyễn"), ("khuyense", "khuyến"),
            ("hoacjw", "hoặc"), ("quanjw", "quặn"), ("quocso", "quốc"),
            ("khuayas", "khuấy"), ("khuaysa", "khuấy"), ("nguayas", "nguấy"),
            ("giuawx", "giữa"), ("giuongwf", "giường"), ("giengse", "giếng"),
            ("gifa", "già"), ("ngoeof", "ngoèo"), ("khuyur", "khuỷu"),
            ("buoior", "buổi"), ("thuese", "thuế"), ("chuotjo", "chuột")
        };
        foreach (var (inp, exp) in telexCases) Check($"Telex({inp})", exp, TypeWord(inp));

        // 2. Double/Triple Key Undo & English Word Protection
        var undoCases = new (string In, string Out)[]
        {
            ("w", "ư"), ("W", "Ư"), ("ww", "w"), ("WW", "W"), ("Ww", "W"), ("www", "ww"),
            ("tww", "tw"), ("trww", "trw"), ("fw", "fw"), ("jw", "jw"),
            ("[", "ơ"), ("[[", "["), ("]", "ư"), ("]]", "]"),
            ("aa", "â"), ("aaa", "aa"), ("aaaa", "aaa"),
            ("ee", "ê"), ("eee", "ee"), ("oo", "ô"), ("ooo", "oo"),
            ("dd", "đ"), ("ddd", "dd"), ("ass", "as"), ("asss", "ass"),
            ("aww", "aw"), ("uww", "uw"), ("add", "add"), ("odd", "odd"),
            ("wwindows", "windows"), ("wword", "word"), ("facebook", "facebook")
        };
        foreach (var (inp, exp) in undoCases) Check($"Undo({inp})", exp, TypeWord(inp));

        // 3. VNI Mode Tests
        var vniCases = new (string In, string Out)[]
        {
            ("sua73", "sửa"), ("sua37", "sửa"), ("duong729", "đường"),
            ("nguyen64", "nguyễn"), ("hoac85", "hoặc"), ("a11", "a1"), ("d99", "d9")
        };
        foreach (var (inp, exp) in vniCases) Check($"VNI({inp})", exp, TypeWord(inp, InputMethodType.Vni));

        // 4. Retroactive Accenting (LoadExistingWord)
        var retroCases = new (string Existing, string Keys, string Expected)[]
        {
            ("sua", "wr", "sửa"), ("di", "d", "đi"), ("hoc", "j", "học"),
            ("duong", "wfd", "đường"), ("bán", "f", "bàn"), ("bán", "z", "ban")
        };
        foreach (var (existing, keys, exp) in retroCases)
        {
            var eng = new VietnameseEngine();
            eng.LoadExistingWord(existing);
            var opt = new EngineOptions(InputMethodType.Telex, CharacterEncodingType.Unicode, true, true, true, false, new CustomKeyMap());
            foreach (char c in keys) eng.ProcessChar(c, in opt);
            Check($"Retro({existing}+{keys})", exp, eng.CurrentUnicodeWord);
        }

        // 5. Encoding Round-Trip Tests (VNI Windows, TCVN3 ABC, VIQR)
        string sample = "Cộng hòa xã hội chủ nghĩa Việt Nam";
        foreach (var enc in new[] { CharacterEncodingType.VniWindows, CharacterEncodingType.Tcvn3Abc, CharacterEncodingType.Viqr })
        {
            string encoded = EncodingConverter.FromUnicode(sample, enc);
            string decoded = EncodingConverter.ToUnicode(encoded, enc);
            // TCVN3 lowercase-only roundtrip comparison ignores case on uppercase accented vowels
            if (enc == CharacterEncodingType.Tcvn3Abc)
                Check($"Encoding({enc})", sample.ToLowerInvariant(), decoded.ToLowerInvariant());
            else
                Check($"Encoding({enc})", sample, decoded);
        }

        // 5b. ALL-CAPS & Mixed-Case Diacritics
        var capsCases = new (string In, string Out)[]
        {
            ("SUAWR", "SỬA"), ("SUARW", "SỬA"), ("VIETEJ", "VIỆT"), ("DUONGFWD", "ĐƯỜNG"),
            ("NGUYENXE", "NGUYỄN"), ("KHUAYAS", "KHUẤY"), ("QUOCSO", "QUỐC"),
            ("Hoacjw", "Hoặc"), ("Truongwf", "Trường"), ("LuU", "LuU")
        };
        foreach (var (inp, exp) in capsCases) Check($"Caps({inp})", exp, TypeWord(inp));

        // 6. Macro Engine Test
        var testSettings = new AppSettings { MacroEnabled = true };
        bool matched = MacroEngine.TryMatch("vn", testSettings, out string rep);
        Check("Macro(vn)", "Việt Nam", matched ? rep : "");

        sb.AppendLine($"=== RINKEY v{Services.SystemService.CurrentVersion} AUTOMATED SELF-TEST ===");
        sb.AppendLine($"Kết quả: {passed}/{total} bài kiểm tra ĐẠT ({(failures.Count == 0 ? "100% PASS" : $"{failures.Count} FAILED")})");
        if (failures.Count > 0)
        {
            sb.AppendLine();
            foreach (string f in failures) sb.AppendLine(f);
        }
        return (failures.Count == 0, passed, total, sb.ToString());
    }
}
